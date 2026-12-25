/// Abstand zur nächsten Grenze oder Küste in Bildpunkten der Karte, auch dort weich, wo ein Bildpunkt viele Punkte des Schirms groß ist. Vorher art_von() festlegen.
float umriss(vec2 uv) {
	vec2 p = uv * vec2(textureSize(besitz, 0)) - 0.5;
	p += (vec2(vn(p * 0.7), vn(p * 0.7 + 40.0)) - 0.5) * 1.6 + (vec2(vn(p * 2.3), vn(p * 2.3 + 40.0)) - 0.5) * 0.5; // ein wenig zerfranst, wie Küsten eben sind
	ivec2 b = ivec2(floor(p + 0.5));
	float hier = art_von(b), gleich = 0.0, alles = 0.0;
	for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++) {
		ivec2 q = b + ivec2(x, y);
		vec2 d = vec2(q) - p;
		float w = exp(-0.45 * dot(d, d));
		alles += w;
		if (abs(art_von(q) - hier) < 0.5) gleich += w;
	}
	return abs(gleich / alles - 0.5) / 0.378;
}
