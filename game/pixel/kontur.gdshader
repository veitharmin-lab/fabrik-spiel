shader_type canvas_item;
render_mode unshaded;
// Umriss um alles, was in der Gruppe gezeichnet ist (siehe RouteOutline). Das Innere bleibt frei, darunter sieht man das Bauteil unverändert.
uniform sampler2D gruppe : hint_screen_texture, repeat_disable, filter_nearest;
uniform vec4 farbe : source_color = vec4(1.0);
uniform vec2 breite = vec2(4.0); // in Punkten auf dem Schirm
float voll(vec2 uv) { return step(0.5, textureLod(gruppe, uv, 0.0).a); }
void fragment() {
	vec2 w = breite * SCREEN_PIXEL_SIZE;
	float nah = 0.0;
	for (int i = 0; i < 8; i++) {
		float a = float(i) * PI / 4.0;
		// Eckig statt rund: so passt der Umriss zu den Bildpunkten
		vec2 d = clamp(vec2(cos(a), sin(a)) * 1.5, -1.0, 1.0);
		for (float r = 1.0; r > 0.2; r -= 1.0 / 3.0) nah = max(nah, voll(SCREEN_UV + d * w * r)); // drei Ringe, sonst reißen schmale Teile Lücken
	}
	COLOR = vec4(farbe.rgb, farbe.a * nah * (1.0 - voll(SCREEN_UV)));
}
