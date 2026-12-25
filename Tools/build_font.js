// Builds the Brickwing block font as a real TrueType file, so ordinary text matches the menu lettering.
// Run from the repository root: node Tools/build_font.js
const fs = require('fs'), path = 'BlockfallSkies/Assets/';
const upper = fs.readFileSync(path + 'Scripts/UI/PixelUi.cs', 'utf8').match(/const string Font = "([0-9A-F ]+)"/)[1].split(' ');
const lower = '2054545478 7F48444438 3844444420 384444487F 3854545418 087E090102 0C5252523E 7F08040478 00447D4000 2040443D00 7F10284400 00417F4000 7C04180478 7C08040478 3844444438 7C14141408 081414187C 7C08040408 4854545420 043F444020 3C4040207C 1C2040201C 3C4030403C 4428102844 0C5050503C 4464544C44'.split(' ');
const map = new Map(); upper.forEach((h, i) => map.set(32 + i, h)); lower.forEach((h, i) => map.set(97 + i, h));
for (const [c, h] of [[91, '007F414100'], [92, '0204081020'], [93, '0041417F00'], [94, '0402010204'], [95, '4040404040'], [96, '0001020400'], [123, '0008364100'], [124, '00007F0000'], [125, '0041360800'], [126, '0804080804'], [0x2019, '0005030000'], [0x2018, '0006050000'], [0x201C, '0705000705'], [0x201D, '0503000503'], [0x2013, '0808080808'], [0x2014, '0808080808'], [0x2026, '4000400040'], [0xB7, '0000080000'], [0xD7, '2214081422'], [0xB0, '0006090906']]) map.set(c, h);
// Letters with tails use three digits a column, because they reach two rows below the line
for (const [ch, h] of [['g', '0381441441440FC'], ['p', '1FC044044044038'], ['q', '0380440440441FC'], ['y', '03C1401401400FC'], ['j', '1001001000FD000']]) map.set(ch.charCodeAt(0), h);
const U = 100, cols = h => { let c = h.match(h.length > 10 ? /.../g : /../g).map(x => parseInt(x, 16)); while (c.length > 1 && !c[0]) c.shift(); while (c.length > 1 && !c[c.length - 1]) c.pop(); return c; };
const glyphs = [{ boxes: [[0, 0, 5, 7]], w: 5 }], cmap = [];
for (const [code, h] of [...map].sort((a, b) => a[0] - b[0])) {
  const boxes = []; let w = 3; if (code !== 32) { const c = cols(h); w = c.length; c.forEach((v, x) => { for (let r = 0; r < 9; r++) if (v >> r & 1) { let e = r; while (e < 8 && v >> (e + 1) & 1) e++; boxes.push([x, 6 - e, x + 1, 7 - r]); r = e; } }); }
  cmap.push([code, glyphs.length]); glyphs.push({ boxes, w });
}
const u16 = v => { const b = Buffer.alloc(2); b.writeUInt16BE(v & 0xffff); return b; }, i16 = u16, u32 = v => { const b = Buffer.alloc(4); b.writeUInt32BE(v >>> 0); return b; }, cat = (...a) => Buffer.concat(a.flat());
const pad = b => b.length % 4 ? cat(b, Buffer.alloc(4 - b.length % 4)) : b;
const glyf = [], loca = [0]; let at = 0, maxPts = 0, maxCon = 0;
for (const g of glyphs) {
  let b = Buffer.alloc(0); if (g.boxes.length) {
    // Boxes in neighbouring columns overlap slightly, so no seam can show between them
    const q = g.boxes.map(([a, b, c, d]) => [a * U, b * U, c * U + (c < g.w ? 2 : 0), d * U]), pts = q.flatMap(([a, b, c, d]) => [[a, b], [a, d], [c, d], [c, b]]);
    maxPts = Math.max(maxPts, pts.length); maxCon = Math.max(maxCon, q.length); const xs = pts.map(p => p[0]), ys = pts.map(p => p[1]); let px = 0, py = 0;
    b = pad(cat(i16(q.length), i16(Math.min(...xs)), i16(Math.min(...ys)), i16(Math.max(...xs)), i16(Math.max(...ys)), q.map((_, i) => u16(i * 4 + 3)), u16(0), Buffer.from(pts.map((_, i) => i ? 1 : 0x41)), pts.map(p => { const d = p[0] - px; px = p[0]; return i16(d); }), pts.map(p => { const d = p[1] - py; py = p[1]; return i16(d); })));
  } g.xMin = g.boxes.length ? Math.min(...g.boxes.map(x => x[0])) * U : 0; glyf.push(b); at += b.length; loca.push(at);
}
const n = glyphs.length, segs = []; for (const [c, g] of cmap) { const s = segs[segs.length - 1]; if (s && s.end === c - 1 && s.delta === g - c) s.end = c; else segs.push({ start: c, end: c, delta: g - c }); } segs.push({ start: 0xffff, end: 0xffff, delta: 1 });
const sc = segs.length, p2 = 2 ** Math.floor(Math.log2(sc)), sub = cat(u16(sc * 2), u16(p2 * 2), u16(Math.log2(p2)), u16(sc * 2 - p2 * 2), segs.map(s => u16(s.end)), u16(0), segs.map(s => u16(s.start)), segs.map(s => u16(s.delta)), segs.map(() => u16(0)));
const names = [[1, 'Brickwing'], [2, 'Regular'], [3, 'Brickwing Regular'], [4, 'Brickwing'], [6, 'Brickwing']].map(([id, s]) => [id, Buffer.from(s, 'utf16le').swap16()]); let no = 0;
const adv = g => (g.w + 1) * U, tables = {
  'OS/2': cat(u16(3), i16(550), u16(400), u16(5), u16(0), Array(10).fill(i16(0)), i16(0), Buffer.alloc(10), u32(1), u32(0), u32(0), u32(0), Buffer.from('BRKW'), u16(0x40), u16(32), u16(0x2026), i16(800), i16(-200), i16(100), u16(800), u16(200), u32(1), u32(0), i16(500), i16(700), u16(0), u16(32), u16(1)),
  cmap: cat(u16(0), u16(1), u16(3), u16(1), u32(12), u16(4), u16(sub.length + 6), u16(0), sub), glyf: cat(glyf),
  head: cat(u32(0x10000), u32(0x10000), u32(0), u32(0x5F0F3CF5), u16(3), u16(1000), Buffer.alloc(16), i16(0), i16(-200), i16(502), i16(700), u16(0), u16(8), i16(2), i16(1), i16(0)),
  hhea: cat(u32(0x10000), i16(800), i16(-200), i16(100), u16(600), i16(0), i16(0), i16(502), i16(1), i16(0), i16(0), Buffer.alloc(8), i16(0), u16(n)), hmtx: cat(glyphs.map(g => cat(u16(adv(g)), i16(g.xMin)))), loca: cat(loca.map(u32)),
  maxp: cat(u32(0x10000), u16(n), u16(maxPts), u16(maxCon), u16(0), u16(0), u16(1), Array(8).fill(u16(0))),
  name: cat(u16(0), u16(names.length), u16(6 + names.length * 12), names.map(([id, b]) => { const r = cat(u16(3), u16(1), u16(0x409), u16(id), u16(b.length), u16(no)); no += b.length; return r; }), names.map(x => x[1])), post: cat(u32(0x30000), u32(0), i16(-100), i16(100), u32(0), Buffer.alloc(16))
};
const sum = b => { let s = 0; b = pad(b); for (let i = 0; i < b.length; i += 4) s = (s + b.readUInt32BE(i)) >>> 0; return s; }, keys = Object.keys(tables).sort((a, b) => a < b ? -1 : 1), k2 = 2 ** Math.floor(Math.log2(keys.length));
let off = 12 + keys.length * 16; const dir = [], body = []; let headAt = 0; for (const k of keys) { const b = tables[k]; if (k === 'head') headAt = off; dir.push(cat(Buffer.from(k), u32(sum(b)), u32(off), u32(b.length))); body.push(pad(b)); off += pad(b).length; }
const file = cat(u32(0x10000), u16(keys.length), u16(k2 * 16), u16(Math.log2(k2)), u16(keys.length * 16 - k2 * 16), dir, body); file.writeUInt32BE((0xB1B0AFBA - sum(file)) >>> 0, headAt + 8);
fs.writeFileSync(path + 'Resources/Fonts/Brickwing.ttf', file); console.log(n + ' glyphs, ' + file.length + ' bytes');
