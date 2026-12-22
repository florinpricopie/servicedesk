import assert from 'node:assert/strict';
import { tmpdir } from 'node:os';
import { mkdtempSync, rmSync, writeFileSync, readFileSync, readdirSync } from 'node:fs';
import { spawnSync } from 'node:child_process';
import { test } from 'node:test';
import { Evaluator, Lexer, Parser, data } from '@actions/expressions';
import { parse } from 'yaml';

const directory = new URL('../workflows/', import.meta.url);
const workflows = readdirSync(directory).filter(name => /\.ya?ml$/.test(name));
assert.ok(workflows.length, 'No workflows found');

function dictionary(value) {
  return new data.Dictionary(...Object.entries(value).map(([key, item]) => ({
    key,
    value: typeof item === 'boolean' ? new data.BooleanData(item) :
      typeof item === 'string' ? new data.StringData(item) : dictionary(item),
  })));
}

const scenarios = [
  { event: 'push', visibility: 'public', runs: true },
  { event: 'pull_request', visibility: 'public', runs: true },
  { event: 'push', visibility: 'private', runs: false },
  { event: 'pull_request', visibility: 'private', runs: false },
  { event: 'push', visibility: 'internal', runs: false },
  { event: 'push', visibility: undefined, runs: false },
  { event: 'workflow_dispatch', visibility: 'private', runs: true },
  { event: 'workflow_dispatch', visibility: 'public', runs: true },
];

for (const name of workflows) {
  const workflow = parse(readFileSync(new URL(name, directory), 'utf8'));
  test(`${name}: pin actions and discard checkout credentials`, () => {
    for (const job of Object.values(workflow.jobs)) {
      for (const step of job.steps ?? []) {
        if (step.uses) assert.match(step.uses, /@[a-f0-9]{40}$/);
        if (step.uses?.startsWith('actions/checkout@')) assert.equal(step.with['persist-credentials'], false);
      }
    }
  });
  if (name === 'release.yml') continue;
  test(`${name}: supports automatic events and explicit manual execution`, () => {
    for (const event of ['push', 'pull_request', 'workflow_dispatch']) {
      assert.ok(Object.hasOwn(workflow.on, event), `Missing trigger: ${event}`);
    }
    assert.ok(Object.keys(workflow.jobs).length, 'No jobs found');
  });
  for (const [jobName, job] of Object.entries(workflow.jobs)) {
    if (jobName === 'summary') continue;
    test(`${name}: ${jobName} respects repository visibility and manual execution`, () => {
      assert.equal(typeof job.if, 'string', 'Every job must have a condition');
      const condition = job.if.replace(/^\s*\$\{\{([\s\S]*)\}\}\s*$/, '$1');
      const expression = new Parser(new Lexer(condition).lex().tokens, ['github'], []).parse();
      for (const scenario of scenarios) {
        const repository = scenario.visibility ? { visibility: scenario.visibility } : {};
        const context = dictionary({ github: { event_name: scenario.event, event: { repository } } });
        const result = new Evaluator(expression, context).evaluate();
        assert.equal(result.coerceString(), String(jobName === 'codeql' ? scenario.visibility === 'public' : scenario.runs), `${scenario.event}, ${scenario.visibility ?? 'missing visibility'}`);
      }
    });
  }
}

const load = name => parse(readFileSync(new URL(name, directory), 'utf8'));
const ci = load('ci.yml');
const release = load('release.yml');

test('summary rejects failures, cancelled jobs and unexpected skips', () => {
  const { summary, ...jobs } = ci.jobs;
  assert.deepEqual([...summary.needs].sort(), Object.keys(jobs).sort());
  assert.match(summary.if, /^always\(\)/);
  function run(isPublic, changes) {
    const results = Object.fromEntries(summary.needs.map(name => [name, { result: 'success' }]));
    for (const [name, result] of Object.entries(changes)) results[name].result = result;
    return spawnSync('bash', ['-eo', 'pipefail', '-c', summary.steps[0].run], {
      env: { PATH: process.env.PATH, PUBLIC: String(isPublic), RESULTS: JSON.stringify(results), GITHUB_STEP_SUMMARY: '/dev/null' },
    }).status;
  }
  assert.equal(run(true, {}), 0);
  assert.equal(run(false, { codeql: 'skipped' }), 0);
  for (const result of ['skipped', 'failure', 'cancelled']) assert.notEqual(run(true, { browser: result }), 0);
  assert.notEqual(run(true, { codeql: 'skipped' }), 0);
});

test('manual runs rehearse without granting either publishing job', () => {
  assert.deepEqual(release.on.push.tags, ['v*']);
  assert.equal(release.on.workflow_dispatch.inputs.version.default, 'v0.0.0');
  assert.deepEqual(ci.on.push, { branches: ['**'] });
  const tag = 'v1.2.3';
  for (const job of ['verify', 'images', 'release']) {
    const expr = new Parser(new Lexer(release.jobs[job].if).lex().tokens, ['github', 'needs'], []).parse();
    function runs({ repo = 'florinpricopie/servicedesk', visibility = 'public', type = 'tag', forced = false,
      deleted = false, created = true, event = 'push', name = tag }) {
      const github = { repository: repo, ref_type: type, ref_name: name, event_name: event,
        event: { repository: { visibility }, forced, deleted, created } };
      return new Evaluator(expr, dictionary({ github, needs: { verify: { outputs: { version: tag } } } }))
        .evaluate().coerceString();
    }
    assert.equal(runs({}), 'true');
    assert.equal(runs({ event: 'workflow_dispatch', visibility: 'private' }), String(job === 'verify'));
    assert.equal(runs({ event: 'workflow_dispatch' }), String(job === 'verify'));
    for (const input of [{ repo: 'owner/fork' }, { visibility: 'private' }, { type: 'branch' },
      { forced: true }, { deleted: true }, { created: false }]) assert.equal(runs(input), 'false');
    if (job !== 'verify') assert.equal(runs({ name: 'v1.2.4' }), 'false');
  }
});

test('version validation rejects malformed tags and stale commits', () => {
  function verify(tag, sha = 'head') {
    return spawnSync('bash', ['-c', 'gh() { echo head; }\n' + release.jobs.verify.steps[0].run], {
      env: { GITHUB_EVENT_NAME: 'push', GITHUB_OUTPUT: '/dev/null', GITHUB_REF_NAME: tag, GITHUB_SHA: sha, GITHUB_REPOSITORY: 'owner/repo' },
    }).status;
  }
  assert.equal(verify('v1.0.0'), 0);
  assert.notEqual(verify('v1.0.0', 'old'), 0);
  for (const tag of ['v01.0.0', 'v1.2', '1.2.3', 'v1.2.3-rc', 'v1.2.3/test']) assert.notEqual(verify(tag), 0);
});

test('assembly requires a passing CI summary and separate verification on both platforms', () => {
  const { validate, assemble, images, release: publish } = release.jobs;
  assert.equal(validate.uses, './.github/workflows/ci.yml');
  assert.equal(assemble.if, "needs.validate.outputs.summary == 'success'");
  assert.ok(images.needs.includes('assemble'));
  assert.ok(publish.needs.includes('images'));
  assert.deepEqual(images.permissions, { contents: 'read', packages: 'write' });
  assert.deepEqual(publish.permissions, { contents: 'write' });
  for (const job of Object.values(ci.jobs)) {
    assert.equal(job.permissions?.packages, undefined);
    assert.notEqual(job.permissions?.contents, 'write');
  }
  assert.deepEqual(ci.jobs.browser.strategy, ci.jobs['verify-demo'].strategy);
  assert.match(ci.jobs.browser.strategy.matrix.arch, /"amd64","arm64"/);
  assert.equal(ci.jobs['verify-demo'].needs, 'browser');
  const steps = ci.jobs.browser.steps;
  const scan = steps.findIndex(s => s.run?.includes('scan-images.sh'));
  const smoke = steps.findIndex(s => s.run?.includes('smoke-compose.sh'));
  const bundle = steps.findIndex(s => s.run?.includes('bundle.py'));
  assert.ok(scan >= 0 && scan < smoke && smoke < bundle);
});

test('offline publisher rejects duplicate releases, corruption and inaccessible images', t => {
  const script = readFileSync(new URL('../scripts/publish-images.sh', import.meta.url), 'utf8');
  const fake = `
    gh() {
      case "$*" in
        *releases*) if [[ "$MODE" == duplicate ]]; then echo v1.2.3; fi ;;
        *commits*) echo head ;;
        *) echo public ;;
      esac
    }
    docker() {
      echo "$*" >> calls
      case "$1" in
        login|load) cat >/dev/null ;;
        image) echo '[{"Os":"linux","Architecture":"'\${!#}'","Config":{"Labels":{"org.opencontainers.image.source":"https://github.com/florinpricopie/servicedesk","org.opencontainers.image.revision":"head","org.opencontainers.image.version":"v1.2.3"}}}]' | sed 's/servicedesk-ci[^"]*-//g' ;;
        push) [[ "$MODE" != failed ]] ;;
        pull) [[ "$MODE" != private ]] ;;
        buildx)
          if [[ "$*" == *--raw* ]]; then
            echo '{"manifests":[{"platform":{"os":"linux","architecture":"amd64"}},{"platform":{"os":"linux","architecture":"arm64"}}]}'
          elif [[ "$*" == *--format* ]]; then
            printf 'sha256:%064d' 1
          fi ;;
      esac
    }
  `;
  function run(mode) {
    const cwd = mkdtempSync(tmpdir() + '/sd-delivery-');
    t.after(() => rmSync(cwd, { recursive: true, force: true }));
    const setup = `
      touch calls backend.tar frontend.tar
      for suffix in compose linux-amd64 linux-arm64; do
        tar -czf "servicedesk-v1.2.3-$suffix.tar.gz" backend.tar frontend.tar
      done
      shasum -a 256 servicedesk-*.tar.gz > SHA256SUMS
      if [[ "$MODE" == corruption ]]; then echo bad >> SHA256SUMS; fi
    `;
    writeFileSync(cwd + '/simulate.sh', setup + fake + script);
    const result = spawnSync('bash', ['simulate.sh', '.'], { cwd, encoding: 'utf8', env: {
      PATH: process.env.PATH, MODE: mode, GITHUB_REPOSITORY: 'florinpricopie/servicedesk', GITHUB_SHA: 'head',
      GITHUB_OUTPUT: 'output', GITHUB_REF_NAME: 'v1.2.3', GITHUB_ACTOR: 'tester', GH_TOKEN: 'offline',
      GITHUB_ACTIONS: 'true', GITHUB_REF_TYPE: 'tag', GITHUB_EVENT_NAME: 'push',
    } });
    return { ...result, calls: readFileSync(cwd + '/calls', 'utf8') };
  }
  const success = run('ok');
  assert.equal(success.status, 0, success.stderr);
  assert.equal(success.calls.match(/^push /gm)?.length, 4);
  assert.equal(success.calls.match(/^pull /gm)?.length, 4);
  for (const mode of ['duplicate', 'corruption', 'failed', 'private']) {
    const result = run(mode);
    assert.notEqual(result.status, 0, mode);
    if (['duplicate', 'corruption'].includes(mode)) assert.equal(result.calls, '');
  }
});
