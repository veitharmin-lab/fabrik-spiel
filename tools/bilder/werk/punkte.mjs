// node punkte.mjs ZIEL: Masse aller Saetze, die punkte() mitbringen, fuer den Code des Spiels (game/pixel/werk.json)
import fs from 'fs';const alle={};
for(const f of['mine','kraftwerk','kraft2','kraft3','kran']){if(!fs.existsSync(f+'.js'))continue;const m=await import('./'+f+'.js');if(m.punkte)Object.assign(alle,m.punkte())}
fs.writeFileSync(process.argv[2],JSON.stringify(alle,(k,v)=>Array.isArray(v)&&typeof v[0]!='object'?v:v,1).replace(/\n\s+(-?[\d.]+,?)/g,'$1').replace(/\n\s+\]/g,']')+'\n');
