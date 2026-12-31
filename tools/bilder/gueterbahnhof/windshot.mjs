// node windshot.mjs ZIEL [Muster] [Teile]: rendert alle Bilder, deren Name passt, nach ZIEL (JSON).
import {createRequire} from 'module';import fs from 'fs';const {chromium}=createRequire('/opt/node22/lib/node_modules/')('playwright');
const [,,ziel,only='',teile='4']=process.argv;const t0=Date.now();
const lauf=async i=>{const b=await chromium.launch({executablePath:'/opt/pw-browsers/chromium',args:['--use-angle=swiftshader','--enable-unsafe-swiftshader','--ignore-gpu-blocklist']});
 const p=await b.newPage();p.on('console',m=>m.type()=='error'&&console.log(m.text().slice(0,900)));p.on('pageerror',e=>console.log('ERR',e.stack));await p.setContent('<body></body>');await p.addScriptTag({path:'windb.js'});
 const r=await p.evaluate(([a,b,c])=>window.kit(+a,+b,c),[i,teile,only]);const q=i==0?await p.evaluate(()=>window.punkte()):null;await b.close();return[r,q]};
const alle=await Promise.all([...Array(+teile).keys()].map(lauf));fs.writeFileSync(ziel,JSON.stringify(alle.flatMap(a=>a[0])));fs.writeFileSync('out/punkte.json',JSON.stringify(alle[0][1],null,1));console.log(alle.flatMap(a=>a[0]).length,'Bilder',Date.now()-t0,'ms');
