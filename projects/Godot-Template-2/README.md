# Godot Template 2 — Notes

This is a Godot project containing assets and `.tres`/`.tscn` scenes. Use the Godot editor/CLI for authoring and exports.

CLI export example (requires configured export preset):

```bash
godot --path Godot-Template-2 --export "Linux/X11" build/game.x86_64
```

Notes for AI agents
- Preserve scene UUIDs in `.tscn` files; prefer editor-driven changes.
- See `/.github/copilot-instructions.md` for workspace conventions.
# GODOT Engine 3D FPP Interaction Demo
[Godot 3.x] First Person Perspective demo/template.

# Features:
* Movement (walking, sprinting, jumping, crouching)
* Using ladders
* Using stairs
* Interaction system
* Picking up (and throwing) objects

Also showcasing:
* Different RigidBody physics
* Animation states for interactable objects

![screenshot]

# Instructions:
* Movement: WASD
* Jump: SPACE
* Walk: ALT
* Sprint: CTRL
* Interact: E
* Pick up/leave: F
* Throw: LMB (hold)
* Reset: R

# It needs some more polish:
There are a couple of things that could be fixed. Mainly rigid objects clipping through walls and through the drawers (when you put a ball into a drawer and close it, the ball clipps through). Not sure how it can be fixed though.


[screenshot]: https://github.com/TheRadMatt/3D-FPP-Interaction-Demo/blob/master/screenshot.PNG "Interaction-Demo in Editor"
[Godot 3.x]: https://godotengine.org/
