// Labor (3x3). Ohne Baender: keine Trichter, keine Rutsche. Strom kommt nur vom Mast, darum ist hinten links Platz fuer den Dachisolator.
// Rechts das Prueffeld: zwei hohe Isolatorsaeulen mit Kupferringen zeigen, dass hier viel Strom gebraucht wird. Links der helle Laborfluegel mit Glasdach.
export function labor({S}){
 const fenster=(k,on,x,y,z,w,h)=>k.box(x,y,z,w,h,.03,on?'window':'windowDark',on?'win':'winD',{b:0});
 const bau=(k,v)=>{const on=v.lit;k.box(1.5,0,1.5,2.96,.08,2.96,'concreteD','conc');
  // Haupthaus hinten
  k.O();k.box(1.02,.06,.86,1.72,1.12,1.2,'wall2','flat');k.box(1.02,1.18,.86,1.82,.08,1.3,'concrete','conc');k.box(1.02,1.24,.86,1.66,.04,1.14,'roofBoiler','flat');
  for(const x of[.2,1.02,1.84])k.box(x,.06,1.47,.09,1.12,.06,'concrete','conc');
  for(let i=0;i<4;i++)fenster(k,on,.4+i*.41,.82,1.475,.2,.22);
  // Kuppel mit Spalt
  k.O();k.cyl(1.42,1.26,.78,.44,.44,.16,'wall1','flat',{seg:28});k.cyl(1.42,1.42,.78,.47,.47,.05,'chimBand','flat',{seg:28});k.ball(1.42,1.46,.78,.43,'turbineRoof','metal',{s:[1,.92,1],seg:28});
  for(let i=0;i<6;i++){const a=.12+i*.23,b=a+.25,p=t=>[1.42,1.46+Math.sin(t)*.41,.78+Math.cos(t)*.445];k.beam(p(a),p(b),.1,.03,'dark','flat',{b:0})}
  // Luefter und Rohr auf dem Dach
  k.O();k.cyl(.42,1.28,1.16,.13,.13,.1,'steel','metal',{seg:16});k.cyl(.42,1.381,1.16,.09,.09,.004,'dark','flat',{seg:14});
  // Laborfluegel vorn mit Glasdach
  k.O();k.box(.98,.06,2.02,1.66,.46,1.1,'wall1','flat');k.box(.98,.52,2.02,1.74,.06,1.18,'concrete','conc');
  for(let i=0;i<5;i++)fenster(k,on,.32+i*.33,.18,2.585,.23,.24);
  k.part();k.quad([.22,.6,2.5],[1.74,.6,2.5],[1.74,.86,1.56],[.22,.86,1.56],on?'bluete2':'glasD','flat');
  for(let i=0;i<=4;i++)k.beam([.22+i*.38,.62,2.5],[.22+i*.38,.88,1.56],.05,.04,'steel','metal');
  for(const t of[0,.5,1])k.beam([.2,.62+.26*t,2.5-.94*t],[1.76,.62+.26*t,2.5-.94*t],.04,.05,'steel','metal');
  // Prueffeld
  k.O();k.box(2.42,.06,1.5,.94,.06,2.6,'concrete','conc');
  k.O();k.box(2.42,.1,.46,.72,.56,.5,'trafo','flat');for(let i=0;i<5;i++)k.box(2.16+i*.13,.16,.74,.05,.42,.08,'trafo','flat',{b:0});k.box(2.42,.66,.46,.78,.05,.56,'roofBoiler','flat');
  const saeule=(x,z,n,r)=>{k.O();k.box(x,.1,z,.36,.1,.36,'steelD','metal');for(let i=0;i<n;i++)k.cyl(x,.2+i*.12,z,.17-.006*i,.11,.09,'insul','flat',{seg:18});const y=.2+n*.12;k.cyl(x,y,z,.07,.07,.12,'steelD','metal',{seg:12});k.torus(x,y+.13,z,r,.06,'copper',true);k.cyl(x,y+.1,z,.09,.09,.07,'steelD','metal',{seg:14});k.beam([x-r,y+.13,z],[x+r,y+.13,z],.05,.04,'copper','metal');return y+.13};
  const a=saeule(2.42,1.12,10,.2),b=saeule(2.42,2.16,7,.2);
  k.O();k.tube([[2.42,.7,.5],[2.42,1.1,.62],[2.42,a-.02,.92]],.05,'copper','metal');k.tube([[2.42,a,1.4],[2.42,a-.16,1.64],[2.42,b+.02,1.88]],.045,'copper','metal');
  // niedriger Zaun ums Prueffeld, Kisten
  k.O();for(let i=0;i<5;i++)k.box(2.0+i*.21,.08,2.74,.04,.26,.04,'steelD','metal',{b:0});k.beam([2.0,.31,2.74],[2.84,.31,2.74],.035,.035,'steel','metal');
  k.box(.3,.08,2.74,.26,.16,.2,'wood','wood')};
 S('labor',3,3,3,(k,v)=>bau(k,v),{base:{lit:0},layers:[['labor_licht',{lit:1}]]});
 S('last_labor',1,1,.5,k=>{k.box(.47,0,.5,.32,.14,.28,'wall2','flat');k.box(.47,.14,.5,.35,.03,.31,'roofBoiler','flat');k.ball(.42,.18,.48,.1,'turbineRoof','metal');k.cyl(.69,0,.5,.05,.04,.22,'insul','flat',{seg:12});k.cyl(.69,.22,.5,.075,.075,.05,'copper','metal',{seg:14})},{noShadow:1});
}
