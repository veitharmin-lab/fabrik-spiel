// Zusaetzliche Farben und Materialarten fuer Solar Stufe 1. Haengt sie an Farbliste (scene.js), Stil C (styles.js) und Artenliste an
import {PAL,T} from './scene.js';import {STYLES} from './styles.js';
export const FARBEN={
 quarzsand:'#b4b1ab',quarzfleck:'#aca595',quarz:'#c9c8c6',quarzD:'#aeabaa',      // Sand, Sandflecken im Feld, matte Brocken
 glas:'#849f9f',glasH:'#a5babb',glasK:'#5f807b',                                 // Scheibe, heller Rand, Kante
 glasW:'#a08674',                                                                  // Scheibe, noch warm
 rad:'#78848c',radD:'#626e77',                                                   // Turbinenrad
 schamotte:'#958c7d',schamotteD:'#7a7266',                                       // feuerfester Stein der Ofenwanne
 zell:'#263d64',zell2:'#2a456f',zellN:'#36527c',zellR:'#8593a2',folie:'#b3b5b1', // Solarzelle, zweiter Ton, Naht, Rahmen, weisse Folie
 schiene:'#8d99a2',schieneD:'#5d6973',                                          // Modulschiene
 gehause:'#808b8a',rippe:'#59656a',klappe:'#8b9391',                             // Wechselrichter
 mantel:'#c2b79f',mantelD:'#a89d86',dammung:'#c2ab74',                           // Waermedaemmung des Sandspeichers
 glut0:'#3a2622',glut1:'#6b2f25',glut2:'#93452a',glut3:'#b9682f',glut4:'#d08a42',glut5:'#e0ab5c'}; // heisser Sand von kalt bis honiggelb
for(const[n,f]of Object.entries(FARBEN)){PAL.push(n);STYLES.c.pal[n]=f}
Object.assign(T,{sand:20,sandweich:21,glas:22,paneel:23,quarz:24,schiene:25});
