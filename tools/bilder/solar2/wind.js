// Alle neuen Bilder fuer Windkraft, sortiert nach Wellen. o sammelt Punkte in Spieleinheiten fuer anleitung.md
import {welle1} from './welle1.js';
import {welle2} from './welle2.js';
import {welle3} from './welle3.js';
import './solar2_farben.js'; // vor solar2.js: haengt neue Farben an die Palette
import {solar2} from './solar2.js';
export function wind(o={}){const L=[];let w=1;const S=(name,W,d,h,build,q={})=>L.push({name,w:W,d,h,build,welle:w,...q});
 w=1;welle1(S,o);w=2;welle2(S,o);w=3;welle3(S,o);w='solar2';solar2(S,o);
 return L}
