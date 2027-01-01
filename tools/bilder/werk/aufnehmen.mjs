// node aufnehmen.mjs ORDNER [Muster] [Teile] [Lagenmuster]: rendert alle Bilder aus ORDNER/b.js, deren Name passt, nach ORDNER/w.json.
import {createRequire} from 'module';import fs from 'fs';const {chromium}=createRequire('/opt/node22/lib/node_modules/')('playwright');
const [,,ziel,only='',teile='8',lage='']=process.argv;const t0=Date.now();
const lauf=async i=>{const b=await chromium.launch({executablePath:'/opt/pw-browsers/chromium',args:['--use-angle=swiftshader','--enable-unsafe-swiftshader','--ignore-gpu-blocklist']});
 const p=await b.newPage();p.on('console',m=>m.type()=='error'&&console.log(m.text().slice(0,900)));p.on('pageerror',e=>console.log('ERR',e.stack));await p.setContent('<body></body>');await p.addScriptTag({path:ziel+'/b.js'});
 const r=await p.evaluate(([a,b,c,d])=>window.kit(+a,+b,c,d),[i,teile,only,lage]);await b.close();return r};
const alle=await Promise.all([...Array(+teile).keys()].map(lauf));fs.writeFileSync(ziel+'/w.json',JSON.stringify(alle.flat()));console.log(alle.flat().length,'Bilder',Date.now()-t0,'ms');
