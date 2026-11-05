import fs from 'node:fs';
const scenes = process.argv.slice(2);
for (const scene of scenes) {
  const yaml = fs.readFileSync(scene, 'utf8');
  const blocks = [...yaml.matchAll(/^--- !u!(\d+) &(-?\d+)\r?\n([\s\S]*?)(?=^--- !u!|$(?![\s\S]))/gm)];
  const objects = new Map();
  const rects = new Map();
  const extras = new Map();
  for (const [,type,id,body] of blocks) {
    const gameObject = body.match(/m_GameObject: \{fileID: (-?\d+)\}/)?.[1];
    if (type === '1') objects.set(id,body.match(/  m_Name: (.*)/)?.[1]);
    if (type === '224') rects.set(id,{id,gameObject,parent:body.match(/m_Father: \{fileID: (-?\d+)\}/)?.[1],body});
    if (type === '114' && gameObject) {
      const parts = extras.get(gameObject) || [];
      const color = body.match(/  m_Color: (.*)/)?.[1];
      const text = body.match(/  m_[tT]ext: (.*)/)?.[1];
      if (color || text) parts.push(`${color ? ' color='+color : ''}${text ? ' text='+text.slice(0,55) : ''}`);
      extras.set(gameObject,parts);
    }
  }
  console.log('\nSCENE '+scene);
  function walk(parent,depth) {
    for (const rect of rects.values()) {
      if (rect.parent !== parent) continue;
      const name = objects.get(rect.gameObject);
      const pos = rect.body.match(/m_AnchoredPosition: (.*)/)?.[1];
      const size = rect.body.match(/m_SizeDelta: (.*)/)?.[1];
      console.log(' '.repeat(depth*2)+name+' @'+pos+' size='+size+(extras.get(rect.gameObject)||[]).join(''));
      walk(rect.id,depth+1);
    }
  }
  walk('0',0);
}
