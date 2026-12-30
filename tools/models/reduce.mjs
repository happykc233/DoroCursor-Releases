import { readFileSync, writeFileSync } from 'node:fs';
import { pathToFileURL } from 'node:url';
const [modulePath, name, input, faceCount, output] = process.argv.slice(2);
const { MeshoptSimplifier: sim } = await import(pathToFileURL(modulePath).href);
await sim.ready;
const data = readFileSync(input);
const vertexCount = data.readUInt32LE(0), indexCount = data.readUInt32LE(4);
const verts = new Float32Array(data.buffer, data.byteOffset + 12, vertexCount * 8);
const indices = new Uint32Array(data.buffer, data.byteOffset + 12 + vertexCount * 32, indexCount);
const attrs = new Float32Array(vertexCount * 2);
const lock = new Uint8Array(vertexCount);
const cells = new Set();
for (let i=0; i<vertexCount; ++i) {
  const off=i*8;
  attrs[2*i] = verts[off+6];
  attrs[2*i+1] = verts[off+7];
  const x = verts[off], y = verts[off+1], z = verts[off+2];
  // Maintain enough vertices to animate the mouth.
  if (name==='doro' && z>.425 && Math.abs(x)<.118 && y>.33 && y<.50) {
      const cell = Math.floor(x*100) + 1000 * Math.floor(y*100);
      if (!cells.has(cell)) {
          cells.add(cell);
          lock[i] = 1;
      }
  }
}
const [result,error]=sim.simplifyWithAttributes(indices, verts, 8, attrs, 2, [.45, .45], lock, Number(faceCount)*3, 0.05, ['Prune','RegularizeLight']);
console.log(name, result.length/3, error, cells.size);
writeFileSync(output, Buffer.from(result.buffer,result.byteOffset,result.byteLength), { flag: 'wx' });
