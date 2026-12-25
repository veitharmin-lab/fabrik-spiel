extends SceneTree
# Schreibt, womit das Spiel gebaut ist und unter welchen Lizenzen es weitergegeben werden darf. Godot kennt seine eigenen Teile selbst.
# Aufruf: godot --headless --path . --script tools/lizenzen.gd -- DATEI   (macht tools/windows-bauen.sh)

const NET = """The MIT License (MIT)

Copyright (c) .NET Foundation and Contributors

All rights reserved.
"""

func _init():
	var out = FileAccess.open(OS.get_cmdline_user_args()[0], FileAccess.WRITE)
	var line = "\n" + "=".repeat(78) + "\n"
	out.store_string("Dieses Spiel benutzt freie Software und eine freie Schrift. Ihre Lizenzen verlangen, dass die folgenden Texte dabeiliegen.\n")
	out.store_string(line + "Schrift Barlow\n" + line + "\n" + FileAccess.get_file_as_string("res://game/ui/Barlow-OFL.txt"))
	var mit = Engine.get_license_text()
	out.store_string(line + ".NET\n" + line + "\n" + NET + "\n" + mit.substr(mit.find("Permission is hereby granted")))
	out.store_string(line + "Godot Engine\n" + line + "\n" + mit)
	out.store_string(line + "Teile, die in der Godot Engine stecken\n" + line)
	for part in Engine.get_copyright_info():
		out.store_string("\n" + part["name"] + "\n")
		for p in part["parts"]:
			for c in p["copyright"]: out.store_string("  Copyright (c) " + c + "\n")
			out.store_string("  Lizenz: " + p["license"] + "\n")
	var texts = Engine.get_license_info()
	for name in texts: out.store_string(line + "Lizenz " + name + "\n" + line + "\n" + texts[name] + "\n")
	out.close()
	quit()
