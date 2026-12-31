import {createRequire} from 'module';import fs from 'fs';const {chromium}=createRequire('/opt/node22/lib/node_modules/')('playwright');
const [,,part,parts,only]=process.argv;const b=await chromium.launch({executablePath:'/opt/pw-browsers/chromium',args:['--use-angle=swiftshader','--enable-unsafe-swiftshader','--ignore-gpu-blocklist']});
const p=await b.newPage();p.on('console',m=>m.type()=='error'&&console.log(m.text().slice(0,900)));p.on('pageerror',e=>console.log('ERR',e.stack));await p.setContent('<body></body>');await p.addScriptTag({path:'kitb.js'});const t=Date.now();
const r=await p.evaluate(([a,b,c])=>window.kit(+a,+b,c),[part,parts,only]);fs.writeFileSync(`out/kit_${part}.json`,JSON.stringify(r));console.log(part,r.length,Date.now()-t);await b.close();
