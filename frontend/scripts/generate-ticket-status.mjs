import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../..');
const source = fs.readFileSync(path.join(root, 'backend/ServiceDesk.Domain/Enums/TicketStatus.cs'), 'utf8');
const body = source.match(/public enum TicketStatus\s*\{([^}]+)\}/)?.[1];
if (!body) throw new Error('TicketStatus enum not found');
const members = body.replace(/\/\/[^\n]*/g, '').split(',').map(x => x.trim()).filter(Boolean).map(definition => {
  const match = definition.match(/^(\w+)\s*=\s*(\d+)$/);
  if (!match) throw new Error(`Status IDs must be explicit positive integers: ${definition}`);
  return { key: match[1], id: Number(match[2]) };
});
const catalog = fs.readFileSync(path.join(root, 'backend/ServiceDesk.Infrastructure/Persistence/StaticData/DescriptorData.cs'), 'utf8');
const descriptors = [...catalog.matchAll(/new\(TicketStatus\.(\w+), "([^"\n]+)", "([^"\n]+)"\)/g)];
if (members.length !== descriptors.length || new Set(members.map(x => x.id)).size !== members.length || members.some(x => x.id <= 0)) throw new Error('Status IDs/descriptors must be unique, positive and complete');
const rows = members.map(({ key, id }) => {
  const matches = descriptors.filter(x => x[1] === key);
  if (matches.length !== 1) throw new Error(`Missing or duplicate descriptor for ${key}`);
  return { key, id, code: matches[0][2], name: matches[0][3] };
});
if (new Set(rows.map(x => x.code)).size !== rows.length) throw new Error('Status codes must be unique');
const output = `// Generated from Domain/Enums/TicketStatus.cs and Persistence/StaticData/DescriptorData.cs. Run npm run generate:statuses.\n` +
  `export enum TicketStatus {\n${rows.map(x => `  ${x.key} = ${x.id},`).join('\n')}\n}\n\n` +
  `export const ticketStatusDescriptors = {\n${rows.map(x => `  [TicketStatus.${x.key}]: { id: TicketStatus.${x.key}, code: ${JSON.stringify(x.code)}, name: ${JSON.stringify(x.name)} },`).join('\n')}\n} as const;\n\n` +
  `export const ticketStatuses = Object.values(ticketStatusDescriptors);\n\n` +
  `export function isTicketStatus(value: unknown): value is TicketStatus {\n  return typeof value === 'number' && Number.isInteger(value) && Object.hasOwn(ticketStatusDescriptors, value);\n}\n`;
const target = path.join(root, 'frontend/src/shared/contracts/ticketStatus.ts');
if (process.argv.includes('--check')) {
  if (!fs.existsSync(target) || fs.readFileSync(target, 'utf8') !== output) throw new Error('Ticket status contract drift: run npm run generate:statuses');
  console.log('Ticket status contract matches backend enum/descriptors.');
} else {
  fs.mkdirSync(path.dirname(target), { recursive: true });
  fs.writeFileSync(target, output);
}
