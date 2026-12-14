// Each area can also import the feature's own types.ts.
const allowed = new Map([
  ['model', ['model']],
  ['api', ['api', 'model']],
  ['state', ['state', 'api', 'model']],
  ['components', ['components', 'state', 'model']],
  ['pages', ['pages', 'components', 'state', 'model']],
]);

const ui = new Set(['components', 'pages']);
const entryFiles = ['index.ts', 'types.ts'];

export function checkFeatureLayout(files) {
  const sources = new Set(files.filter(file => file.startsWith('features/') && /\.(tsx?|css)$/.test(file)));
  const features = new Set();
  const errors = [];
  for (const file of sources) {
    const [, feature, area, ...rest] = file.split('/');
    if (!area) {
      errors.push(`${file}: place source files inside a named feature.`);
      continue;
    }
    features.add(feature);
    if (!rest.length && entryFiles.includes(area)) continue;
    if (!rest.length || !allowed.has(area)) {
      errors.push(`${file}: use index.ts, types.ts or a folder from ${[...allowed.keys()].join(', ')}.`);
    } else if (/\.(tsx|css)$/.test(file) && !ui.has(area)) {
      errors.push(`${file}: views and styles belong in components or pages.`);
    }
  }
  for (const feature of features) {
    for (const entry of entryFiles) {
      const file = `features/${feature}/${entry}`;
      if (!sources.has(file)) errors.push(`${file}: missing feature entry file.`);
    }
  }
  return errors;
}

export function checkFeatureImport(from, to, typeOnly) {
  const [, owner, area] = from.split('/');
  const [root, feature, target] = to.split('/');
  if (root === 'shared') {
    if (to === 'shared/api/http.ts' && area !== 'api') return 'use the HTTP client inside api';
    if (feature === 'ui' && !ui.has(area)) return 'use shared UI inside components or pages';
    if (area === 'model' && feature === 'api') return 'model cannot depend on HTTP infrastructure';
    return;
  }
  if (root !== 'features') return `feature cannot import ${to}`;
  if (feature !== owner) {
    if (!typeOnly || to !== `features/${feature}/types.ts`) {
      return `cross-feature import ${to} must be a type-only contract from types.ts`;
    }
    return;
  }
  if (area === 'index.ts' || target === 'types.ts') return;
  // Derive local types from DTOs without loading a feature's HTTP implementation.
  if (area === 'types.ts' && typeOnly && to.startsWith(`features/${owner}/api/contracts/`)) return;
  if (target === 'index.ts') return 'import the internal module directly instead of the feature entry point';
  if (!allowed.get(area)?.includes(target)) return `${area} cannot import ${to}`;
}
