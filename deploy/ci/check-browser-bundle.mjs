import { lstat, readFile, readdir } from 'node:fs/promises';
import path from 'node:path';

const output = process.argv[2];
if (!output) throw new Error('Specify the Angular browser output directory.');

const files = await readdir(output, { recursive: true });
if (!files.includes('index.html') || !files.some(file => file.endsWith('.js'))) {
  throw new Error('Angular browser output is incomplete.');
}

const forbiddenName = /\.(?:map|zip|bak|mdf|ndf|ldf|dpapi|pfx|pem|key)$|(?:^|[\\/])(?:\.env(?:\.|$)|appsettings(?:\.|$)|secrets\.json$|\.vs(?:[\\/]|$))/i;
const forbiddenText = [
  /Jwt[:_]+SigningKey|ConnectionStrings[:_]|\b(?:ConnectionStrings|SigningKey)\b/i,
  /(?:Server|Data Source|Initial Catalog)\s*=[^;\r\n]+;[^"'\r\n]{0,500}\b(?:Password|Pwd)\s*=/i,
  /https?:\/\/(?:localhost|127\.0\.0\.1|\[::1\]):\d+/i,
  /sourceMappingURL\s*=|-----BEGIN (?:[A-Z]+ )?PRIVATE KEY-----/
];

for (const file of files) {
  const fullPath = path.join(output, file);
  const info = await lstat(fullPath);
  if (info.isSymbolicLink() || forbiddenName.test(file)) {
    throw new Error(`Excluded file or link in browser output: ${file}`);
  }
  if (info.isFile() && /\.(?:js|css|html|json)$/i.test(file)) {
    const content = await readFile(fullPath, 'utf8');
    if (forbiddenText.some(pattern => pattern.test(content))) {
      throw new Error(`Excluded configuration or source map reference in browser output: ${file}`);
    }
  }
}

console.log('Angular production browser output passed safety checks.');
