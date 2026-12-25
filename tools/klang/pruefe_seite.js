const {chromium,devices}=require('playwright');const http=require('http'),fs=require('fs'),path=require('path');
const root=process.argv[2],out=process.argv[3],mode=process.argv[4]||'desk';
const T={'.html':'text/html','.mp3':'audio/mpeg','.mp4':'video/mp4','.jpg':'image/jpeg'};
const srv=http.createServer((q,r)=>{const f=path.join(root,decodeURIComponent(q.url.split('?')[0]).replace(/\/$/,'/index.html'));if(!fs.existsSync(f)){r.writeHead(404);return r.end()}const b=fs.readFileSync(f),g=q.headers.range&&/bytes=(\d+)-(\d*)/.exec(q.headers.range);if(g){const a=+g[1],e=g[2]?+g[2]:b.length-1;r.writeHead(206,{'content-type':T[path.extname(f)],'content-range':`bytes ${a}-${e}/${b.length}`,'accept-ranges':'bytes','content-length':e-a+1});return r.end(b.subarray(a,e+1))}r.writeHead(200,{'content-type':T[path.extname(f)]||'text/plain','accept-ranges':'bytes'});r.end(b)}).listen(0,async()=>{
const url=`http://localhost:${srv.address().port}/`;
const br=await chromium.launch({args:['--autoplay-policy=no-user-gesture-required']});const cx=await br.newContext(mode==='handy'?{...devices['iPhone 13'],defaultBrowserType:undefined}:mode==='schmal'?{viewport:{width:720,height:900}}:{viewport:{width:1366,height:860}});
const p=await cx.newPage();const err=[];p.on('pageerror',e=>err.push('PAGE '+e.message));p.on('console',m=>m.type()==='error'&&err.push(m.text()));
await p.addInitScript(()=>{const C=AudioNode.prototype.connect;window.__rec=[];AudioNode.prototype.connect=function(d,...a){if(d instanceof AudioDestinationNode&&!this.__r){const s=this.context.createScriptProcessor(4096,2,2);s.__r=1;s.onaudioprocess=e=>{const l=e.inputBuffer.getChannelData(0),r=e.inputBuffer.getChannelData(1);if(window.__on)window.__rec.push(Array.from(l,(x,i)=>[(x*32767)|0,(r[i]*32767)|0]).flat())};C.call(this,s);C.call(s,d)}return C.call(this,d,...a)}});
await p.goto(url);await p.waitForTimeout(800);await p.screenshot({path:`${out}/${mode}-1.png`});
const over=await p.evaluate(()=>document.documentElement.scrollWidth-innerWidth);console.log('seitlich über',over);
const rec=async(n,ms)=>{await p.evaluate(()=>{window.__rec=[];window.__on=1});await p.waitForTimeout(ms);const[a,sr]=await p.evaluate(()=>{window.__on=0;const b=window.__rec.flat();const u=new Int16Array(b);let s='';const v=new Uint8Array(u.buffer);for(let i=0;i<v.length;i+=32768)s+=String.fromCharCode(...v.subarray(i,i+32768));return[btoa(s),0]});fs.writeFileSync(`${out}/${n}.pcm`,Buffer.from(a,'base64'))};
await p.click('#start');await p.waitForTimeout(3500);
if(mode==='desk'){
for(const d of['werkstatt','klingend','pixel']){await p.click('#r-'+d);await p.waitForTimeout(1500);await rec(d,8000)}
await p.click('#r-werkstatt');await p.click('[data-k=kraftwerk]');await p.waitForTimeout(800);await p.screenshot({path:`${out}/${mode}-2.png`});await rec('solo',2000);await p.click('[data-k=kraftwerk]');
for(const k of['bauen','abreissen','geht_nicht','klick','vertrag','stufe','forschung']){await p.click('#t-'+k);await p.waitForTimeout(250)}
await p.evaluate(()=>{window.__rec=[];window.__on=1});await p.click('#z-aus');await p.waitForTimeout(4500);await p.screenshot({path:`${out}/${mode}-3.png`});await p.click('#z-nacht');await rec('danach',5000);
const h=p.locator('.klang .hoer');for(const i of[0,1,2,30]){await h.nth(i).click();await p.waitForTimeout(500)}await rec('probe',1000);await h.nth(30).click();
const m=p.locator('.klang .nimm');await m.nth(1).click();await m.nth(5).click();await p.locator('.keins').nth(2).click();await p.fill('#notiz','Test');await p.click('#r-mix');await p.waitForTimeout(1500);
console.log(await p.evaluate(()=>localStorage.getItem('hoerproben')));console.log(await p.evaluate(()=>[...document.querySelectorAll('video')].map(v=>[v.id,v.paused,v.currentTime.toFixed(2),v.playbackRate.toFixed(2)].join(' ')).join(' | ')));await p.reload();await p.waitForTimeout(500);console.log('nach Neuladen gewählt',await p.locator('.probe.gut').count())}
await p.screenshot({path:`${out}/${mode}-voll.png`,fullPage:true});console.log('Fehler',err);await br.close();srv.close()});
