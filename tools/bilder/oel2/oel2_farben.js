// Zusaetzliche Farben fuer Oel, Teil 2: Kolonne, Dieselgeneratorfarm, Koker, Einpresssonde, Koks. Haengt sie an Palette und Stil C an, scene.js und styles.js bleiben unveraendert
import {PAL} from './scene.js';import {STYLES} from './styles.js';
export const FARBEN={
 // Rohre nach Stoff: Rohoel schwarzbraun, Schweroel mit hellem Daemmstoff, Diesel glatt grau mit Bernsteinring, Gas duenn und hell
 rohoel:'#54433a',flanschR:'#3d3029',flansch:'#434a51',blind:'#6b6f70',schraube:'#a3a5a0',mantelO:'#bfb196',mantelB:'#8b8069',diesel:'#8d979e',dieselH:'#a3adb3',bernstein:'#c08a3e',gasrohr:'#c9cdc8',gasrohrD:'#a3a9a6',
 messing:'#a98746',messingD:'#7d6335',
 // Turm: unten schwer und dunkel, oben leicht und hell
 turmU:'#6f665d',turmM:'#82888a',turmO:'#a9b0b0',boden:'#5a5f63',gelaender:'#a4834c',laufsteg:'#7d8488',
 ofenstein:'#7c564b',ofensteinD:'#5f423c',oelfleck:'#5d5f60',
 // Schiffsdiesel: altes gruengraues Maschinenlack
 motor:'#5a6f64',motorD:'#46574f',motorH:'#6f8377',schwung:'#a9b3b6',isoHell:'#a8a79d',isoKupfer:'#a56f4e',auspuff:'#5b4a44',
 // Koker
 gestaenge:'#aab2b4',trommel:'#666c70',trommelD:'#4a4f54',trommelO:'#6d7478',
 // Koks: mattes Mittelgrau, deutlich heller als Kohle (#262a33) und als das Band
 flammeA:'#d1803f',flammeB:'#e6b968',koks:'#85878b',koksD:'#7b7d81',koksP:'#4a4c52',
 sonde:'#74828a',kolben:'#8d5f4c',
 kopfstueck:'#8f979a'};
for(const[n,f]of Object.entries(FARBEN)){if(!PAL.includes(n))PAL.push(n);STYLES.c.pal[n]=f}
