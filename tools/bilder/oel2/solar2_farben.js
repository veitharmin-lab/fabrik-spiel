// Zusaetzliche Farben fuer Solar Stufe 2 und 3. Haengt sie an Palette und Stil C an, styles.js und scene.js bleiben unveraendert
import {PAL} from './scene.js';import {STYLES} from './styles.js';
// Spiegel und glatte Flaechen der Art 'fluegel' werden von der Beleuchtung warm aufgehellt: hier steht die Farbe, die im Bild ankommen soll
const ziel=h=>'#'+[1.155,1.1,.99].map((f,i)=>Math.min(255,Math.round(parseInt(h.slice(1+2*i,3+2*i),16)/f)).toString(16).padStart(2,'0')).join('');
export const FARBEN={
 // Spiegel: Spiegelung des bewoelkten Himmels, von Boden/Horizont (0) bis hellste Wolke (5)
 spiegel0:ziel('#61737f'),spiegel1:ziel('#718593'),spiegel2:ziel('#8297a5'),spiegel3:ziel('#95a9b6'),spiegel4:ziel('#a9bcc7'),spiegel5:ziel('#c0cfd6'),
 spiegelRueck:'#6d7880',
 russ0:'#3c3e43',russ1:'#414347',russ2:'#46484c',russ3:'#4b4c50',russ4:'#505154',russ5:'#565759', // Russ auf den Spiegeln, sechs fast gleiche Grautoene als Koernung
 // Turm und Sand
 turmSand:'#a79c86',turmSandD:'#8d836f',sand:'#a8a295',
 // Glut im Kopf des Turms: 0 kalt, 1 dunkelrot bis 5 helles Honiggelb, gleiche Toene wie der Sandspeicher. Gilt auch fuer heissen Sand auf den Rutschen
 kopf0:'#33302f',kopf1:'#6b2f25',kopf2:'#93452a',kopf3:'#b9682f',kopf4:'#d79245',kopf5:'#e6b566',
 // Lichtbogen im Siliziumofen: fahlviolett bis weiss
 bogen0:'#37333d',bogen1:'#565066',bogen2:'#7d7694',bogen3:'#a8a2bd',bogen4:'#cfcadb',bogen5:'#ebe8ee',
 // Kristallmodul: fast schwarze Zellen, feine Naehte, helle Ecken, Rahmen hell und warm. Schiene und Kasten wie beim Modul aus Stufe 1
 kzell:'#121726',kzell2:'#181e30',kzellN:'#29334b',kzellE:'#7d8eac',kzellR:'#a7a8ac',schiene:'#8d99a2',schieneD:'#5d6973',gehause:'#808b8a',
 schamotte:'#a99b84',schamotteD:'#8c7f6b',quarzsand:'#b4b1ab',
 // Silizium: dunkles, blaugraues Metall mit hellen Bruchflaechen. Kristall: fast schwarz, glatt
 silizium:'#5e6b7b',siliziumD:'#434e5d',siliziumH:'#b4c1cb',stab:'#232835',stabM:'#454f61',stabH:'#93a5b8',seil:'#aab0b4',
 kristall:'#303848',kristallH:'#8ea0b4',
 // Werke: helle Sandwaende, blaugraues Blechdach
 solarWand:'#aba28c',solarDach:'#5c6b77',scheibe:ziel('#8fa9a8'),kante:'#c9d4d6',filz:'#cfc6b2',
};
for(const[n,f]of Object.entries(FARBEN)){if(!PAL.includes(n))PAL.push(n);STYLES.c.pal[n]=f}
