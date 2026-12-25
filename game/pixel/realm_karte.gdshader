shader_type canvas_item;
// Boden von Land und Kontinent. Liegt auf einem Rechteck genau über der Karte.
#include "res://game/pixel/realm.gdshaderinc"
uniform sampler2D boden : filter_linear_mipmap, repeat_disable;
uniform sampler2D angaben : filter_linear, repeat_disable;     // Rot: Abstand zur Grenze, Grün: Abstand zur Küste, Alpha: Wasser
uniform sampler2D besitz : filter_nearest, repeat_disable;     // dasselbe Bild, für die Nummer des Orts in Blau
uniform sampler2D wolken : filter_linear, repeat_disable;      // ein Texel je Feld: wie bewölkt
uniform sampler2D verlauf : filter_linear, repeat_enable;      // Farbe des Lichts über den Tag, Alpha: Stärke der Lichter
uniform sampler2D farbfelder : filter_nearest, repeat_disable; // ein Texel je Feld: wie gut es passt, siehe feldfarbe()
uniform sampler2D gruben : filter_linear, repeat_disable;      // ein Texel je Feld, Rot: so weit ausgebaggert und voll Wasser gelaufen
uniform vec2 felder = vec2(44.0, 28.0);
uniform float zoom = 1.0;       // Bildschirmpunkte je Bildpunkt der Karte
uniform float tag = 0.3;        // Uhrzeit in der Mitte der Karte
uniform float zone = 0.0;       // Zeitunterschied zwischen links und rechts
uniform float zug = 0.0;        // so viele Felder sind die Wolken schon gezogen
uniform float dunst = 0.0;      // 1 = im Nebel, nur Umrisse
uniform vec3 nebellicht = vec3(1.0); // Tageszeit auf dem Nebel
uniform float frei = 0.0;       // so weit um die Heimat hat sich der Nebel schon gelichtet, in Feldern
uniform vec2 heimat = vec2(22.0, 14.0);
uniform float gezeigt = -1.0;   // dieser Ort ist gerade gemeint
uniform float raster = 0.0;     // Feldlinien beim Bauen
uniform float alpha = 1.0;
varying vec2 schirm;
float art_von(ivec2 q) { vec4 t = texelFetch(besitz, clamp(q, ivec2(0), textureSize(besitz, 0) - 1), 0); return t.g < 0.502 ? -9.0 : t.b * 255.0; }
#include "res://game/pixel/realm_umriss.gdshaderinc"
void vertex() { schirm = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy; }
void fragment() {
	vec2 dx = dFdx(UV), dy = dFdy(UV), f = UV * felder, px = f * vec2(32.0, 25.0), b = floor(px);
	vec4 a = texture(angaben, UV);
	float weit = 1.0 / zoom, grenze = a.r * 255.0 / 16.0, kueste = (a.g - 0.502) * 255.0 / 3.1;
	float klar = 1.0 - dunst;
	if (frei > 0.0) klar = max(klar, smoothstep(frei + 1.5, frei - 1.5, length((f - heimat) * vec2(1.0, 0.78)) + (fbm(f * 0.45) - 0.5) * 6.0));
	vec2 e = min(px, felder * vec2(32.0, 25.0) - px);
	vec3 c = vec3(0.0);
	if (klar > 0.0) {
		c = pixel(boden, UV, dx, dy).rgb;
		if (dunst > 0.25 && frei <= 0.0) c = mix(c, texture(boden, UV).rgb, smoothstep(0.25, 0.60, dunst)); // im Dunst hinter der näheren Karte verschwimmen die groben Pixel
		if (a.a > 0.5 && zoom > 0.35) { // Wellen ziehen langsam
			float w1 = vn(floor(vec2(b.x * 0.45, b.y * 1.7) + vec2(floor(TIME * 1.6), 0.0)) * 0.37), w2 = vn(floor(vec2(b.x * 0.4, b.y * 1.5) - vec2(floor(TIME * 1.6), 0.0)) * 0.41 + 90.0);
			c *= w1 > 0.66 && w2 > 0.60 ? 1.10 : w1 < 0.30 && w2 < 0.42 ? 0.95 : 1.0;
		}
		// Ausgebaggerte Kohle läuft voll: aus vielen Feldern wird ein zusammenhängender See
		bool nass = false;
		float see = texture(gruben, (f + vec2(vn(b * 0.045 + 7.0), vn(b * 0.045 + 31.0)) * 0.5 - 0.25) / felder).r;
		if (see > 0.05) {
			see += (vn(b * 0.13) - 0.5) * 0.22 + (vn(b * 0.33 + 9.0) - 0.5) * 0.12 - 0.44;
			float korn = 0.94 + 0.12 * h1(b);
			if (see > 0.17) c = (see > 0.30 ? vec3(0.225, 0.330, 0.365) : vec3(0.290, 0.415, 0.440)) * (vn(floor(vec2(b.x * 0.4 + floor(TIME * 1.2), b.y * 1.5)) * 0.41) > 0.72 ? 1.10 : 1.0);
			else if (see > 0.14) c = vec3(0.470, 0.470, 0.400) * korn;
			else if (see > 0.06) c = vec3(0.300, 0.245, 0.200) * korn;
			else if (see > 0.0) c = vec3(0.385, 0.325, 0.250) * korn;
			nass = see > 0.0;
			if (see <= 0.0 && see > -0.08) c = mix(c, vec3(0.330, 0.330, 0.230), 0.5);
		}
		float o = floor(texture(besitz, UV).b * 255.0 + 0.5);
		// Grenzen: ein dunkler Strich, auf der Seite des gezeigten Orts hell
		float strich = 1.0 - smoothstep(0.35 + 0.45 * weit, 0.75 + 0.95 * weit, grenze);
		if (kueste > 0.0 && !nass) c = mix(c, c * 0.60, strich * 0.62);
		if (gezeigt >= 0.0 && abs(o - gezeigt) < 0.5 && kueste > 0.0) { c = mix(c, vec3(0.89, 0.87, 0.82), 0.75 * (1.0 - smoothstep(1.0 * weit, 2.2 * weit, min(grenze, kueste)))); c *= 1.05; }
		// Einfärbung und Feldlinien beim Bauen
		vec2 im = abs(fract(f) - 0.5);
		c = feldfarbe(c, floor(texture(farbfelder, UV).r * 255.0 + 0.5), im);
		if (raster > 0.0) { vec2 l = (0.5 - im) * vec2(32.0, 25.0); c = mix(c, c * 0.72, raster * 0.5 * (1.0 - smoothstep(0.3 * weit, 1.0 * weit, min(l.x, l.y)))); }
		// Schatten der Wolken, Licht kommt von links vorn
		vec2 q = (b + 0.5) / vec2(32.0, 25.0) + vec2(-0.7, 0.7);
		float art = wolkenart(texture(wolken, q / felder).r, fbm((q - vec2(zug, 0.0)) * vec2(0.62, 0.95)));
		if (art > 0.5) c *= mix(vec3(1.0), vec3(0.80, 0.82, 0.88), art > 1.5 ? 1.0 : 0.6);
		c *= texture(verlauf, vec2(tag + (UV.x - 0.5) * zone, 0.5)).rgb;
	}
	if (klar < 1.0) {
		vec4 n = nebel(schirm, TIME);
		float dick = 1.0 * weit, linie = 1.0 - smoothstep(dick, dick * 1.6, min(kueste > 0.0 ? grenze : 99.0, abs(kueste)));
		if (zoom > 1.5) { // stark vergrößert wäre der Umriss sonst eine Treppe
			linie = mix(linie, 1.0 - smoothstep(1.0 * weit, 1.7 * weit, umriss(UV)), smoothstep(1.5, 2.2, zoom));
		}
		linie *= smoothstep(10.0, 90.0, min(e.x, e.y)); // im Nebel verlieren sich die Umrisse, man soll das Ende der Karte nicht sehen
		vec3 d = mix(n.rgb * (kueste > 0.0 ? 1.0 + 0.045 * smoothstep(10.0, 130.0, min(e.x, e.y)) : 1.0), UMRISS, linie * 0.75 * (0.30 + 0.70 * n.w));
		c = mix(d * nebellicht, c, klar);
	}
	// Der Rand der Karte läuft über zwei Felder aus
	float rand = smoothstep(0.0, 1.0, min(e.x, e.y) / 70.0 - (vn(b * 0.08) * 0.6 + vn(b * 0.25) * 0.4) * 0.8);
	COLOR = vec4(c, alpha * rand);
}
