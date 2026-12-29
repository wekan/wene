// Refresh the offline layout from the same portable catalog as WeLite.
'use strict';
const path = require('node:path');
const fs = require('node:fs');
const root = path.resolve(process.argv.slice(2).find(arg => arg !== '--check') || path.join(__dirname, '../../../..'));
const { cardSettings } = require(path.join(root, 'releases/core/card-settings.cjs'));
const en = require(path.join(root, 'imports/i18n/data/en.i18n.json'));
const lines = ['/* Generated with node tools/card_fields.cjs from WeKan card settings. */'];
for (const field of cardSettings().fields) {
  const values = [field.section, en[field.sectionLabel], field.key, field.anchor,
    field.flag, en[field.label], field.path, Number(field.enabled)];
  if (values.some(value => value == null)) throw Error(field.key);
  lines.push('{' + values.map(value => JSON.stringify(value)).join(',') + '},');
}
const output = lines.join('\n') + '\n';
if (process.argv.includes('--check')) {
  const file = path.join(__dirname, '../src/SQLiteVB/fields.inc');
  if (fs.readFileSync(file, 'utf8') !== output) throw Error('Regenerate ' + file);
} else {
  process.stdout.write(output);
}
