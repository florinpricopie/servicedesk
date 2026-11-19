import assert from 'node:assert/strict';
import { readFileSync, readdirSync } from 'node:fs';
import { test } from 'node:test';
import { Evaluator, Lexer, Parser, data } from '@actions/expressions';
import { parse } from 'yaml';

const directory = new URL('../workflows/', import.meta.url);
const workflows = readdirSync(directory).filter(name => /\.ya?ml$/.test(name));
assert.ok(workflows.length, 'No workflows found');

function dictionary(value) {
  return new data.Dictionary(...Object.entries(value).map(([key, item]) => ({
    key,
    value: typeof item === 'string' ? new data.StringData(item) : dictionary(item),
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
  test(`${name}: supports automatic events and explicit manual execution`, () => {
    for (const event of ['push', 'pull_request', 'workflow_dispatch']) {
      assert.ok(Object.hasOwn(workflow.on, event), `Missing trigger: ${event}`);
    }
    assert.ok(Object.keys(workflow.jobs).length, 'No jobs found');
  });
  for (const [jobName, job] of Object.entries(workflow.jobs)) {
    test(`${name}: ${jobName} respects repository visibility and manual execution`, () => {
      assert.equal(typeof job.if, 'string', 'Every job must have a condition');
      const condition = job.if.replace(/^\s*\$\{\{([\s\S]*)\}\}\s*$/, '$1');
      const expression = new Parser(new Lexer(condition).lex().tokens, ['github'], []).parse();
      for (const scenario of scenarios) {
        const repository = scenario.visibility ? { visibility: scenario.visibility } : {};
        const context = dictionary({ github: { event_name: scenario.event, event: { repository } } });
        const result = new Evaluator(expression, context).evaluate();
        assert.equal(result.coerceString(), String(scenario.runs), `${scenario.event}, ${scenario.visibility ?? 'missing visibility'}`);
      }
    });
  }
}
