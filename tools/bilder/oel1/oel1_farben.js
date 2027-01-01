// Zusaetzliche Farben und Materialarten fuer Oel Teil 1. Haengt sie an Farbliste (scene.js), Stil C (styles.js) und Artenliste an
import {PAL,T} from './scene.js';import {STYLES} from './styles.js';
export const FARBEN={
 oelrohr:'#434a51',oelrohrD:'#31373d',schelle:'#7b7f80',niete:'#80868a',rohrhell:'#59626a',                       // Leitungsrohr, Naht und Muffe, Schelle
 rohoel:'#4a3a30',rohoelD:'#33281f',                                            // Flansch fuer Rohoel, schwarzbraun
 blind:'#6b6f70',schraube:'#a3a5a0',                                            // Blinddeckel, Schrauben
 messing:'#a98746',messingD:'#7d6335',                                          // Ventile, Schauglaeser
 glasleer:'#75827f',                                                             // Fenster ohne Inhalt
 stoffRoh:'#35251b',stoffSchwer:'#14130f',stoffDiesel:'#97703a',stoffGas:'#aebfc6',dieselH:'#c49a5c',gasBand:'#7d8f98', // Stoffe im Schauglas
 daemm:'#b6ae98',daemmD:'#948c78',                                              // heller Daemmstoff um warme Rohre
 gewicht:'#7a4238',pferd:'#bb9a5e',getriebe:'#4f5a58',                                          // Gegengewicht, Getriebe
 fett:'#3a322a',                                                                 // Oelflecken auf Beton
 kesselblech:'#a3a69c',kesselblechD:'#7f827b',nietT:'#cbcabd',kesselrand:'#a2a59c',schlund:'#24272a',deck:'#7c8280',deckD:'#666c6a', // Tank
 boiler:'#57544f',boilerD:'#3b3937',boilerB:'#68655f',front:'#6f6b64',frontH:'#8a857a',luke:'#17161a',schlot:'#77716a'};                           // Kessel des Oelkraftwerks
for(const[n,f]of Object.entries(FARBEN)){if(!PAL.includes(n))PAL.push(n);STYLES.c.pal[n]=f}
Object.assign(T,{rohr:40,stoff:41});
