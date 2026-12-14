import { fileURLToPath } from 'node:url';
import { checkBoundaries } from './boundaries.mjs';

const sourceRoot = fileURLToPath(new URL('../src', import.meta.url));
const { errors, fileCount } = checkBoundaries(sourceRoot);

if (errors.length) {
  console.error(errors.join('\n'));
  process.exitCode = 1;
} else {
  console.log(`Frontend boundaries checked (${fileCount} source files; no forbidden imports or cycles).`);
}
