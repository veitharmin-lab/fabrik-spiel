shader_type canvas_item;
// Wolken über Land und Kontinent. Sie ziehen mit dem Wetter des Spiels, liegen über den Kraftwerken und werden beim Heranzoomen durchsichtig.
#include "res://game/pixel/realm.gdshaderinc"
uniform sampler2D wolken : filter_linear, repeat_disable;
uniform sampler2D verlauf : filter_linear, repeat_enable;
uniform vec2 felder = vec2(44.0, 28.0);
uniform float tag = 0.3;
uniform float zone = 0.0;
uniform float zug = 0.0;
uniform float alpha = 1.0;
void fragment() {
	vec2 px = floor(UV * felder * vec2(32.0, 25.0)), q = (px + 0.5) / vec2(32.0, 25.0);
	float art = wolkenart(texture(wolken, q / felder).r, fbm((q - vec2(zug, 0.0)) * vec2(0.55, 0.75)));
	if (art < 0.5) discard;
	vec2 e = min(q, felder - q);
	vec3 c = wolkenton(art) * texture(verlauf, vec2(tag + (UV.x - 0.5) * zone, 0.5)).rgb;
	COLOR = vec4(c, alpha * (art > 1.5 ? 0.62 : 0.34) * smoothstep(0.2, 2.2, min(e.x, e.y)));
}
