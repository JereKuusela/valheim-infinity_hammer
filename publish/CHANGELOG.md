- v1.99
  - Adds field `id` to tools to reference tools from the code. Referenced tools update automatically and missing ones are added. Existing default tools are migrated.
  - Adds field `enabled` to tools.
  - Adds `ToolApi` for other mods to register tools.
  - Adds server provided tools. Tools with `id` and `command` on the server are available to clients with `tool_enable`, `tool_disable`, `tool_sources` and `hammer_menu sources`.
  - Adds files `infinity_tool_sources.yaml` and `infinity_tool_sources_server.yaml` to show the full data of default, mod and server tools.

- v1.98
  - Adds `tool_vegetation` alias for the new `spawn_vegetation` command.
  - Adds `hammer_move_mode` command to choose which directions the placement moves. Thanks Zeall!
  - Adds a status effect icon when the placement is frozen. Thanks Zeall!
  - Adds new setting to organize build menu categories. Thanks Zeall!
  - Adds field `rowBreak` to tools to force a new row in the build menu. Thanks Zeall!
  - Changes area selection to use the hovered object as center. Thanks Zeall!
  - Changes tools that follow another piece in build menu to stay visible even when the target piece is not visible. Thanks Zeall!
  - Fixes hammer terrain and hammer paint not working as the first parameter. Thanks Zeall!
  - Fixes missing parameters in the hammer and hammer_mark autocomplete. Thanks Zeall!
  - Fixes `hammer_repair` command selecting something else than the repair. Thanks Zeall!
  - Fixes clicking on repair tool sometimes selecting something else. Thanks Zeall!

- v1.97
  - Adds placement info to the crosshair while building. Thanks Zeall!
  - Adds tool key hints to the build menu UI. Thanks Zeall!
  - Adds support for adding custom categories for tools.
  - Fixes tool swapping not working correctly when using vanilla copy piece feature. Thanks Zeall!
  - Fixes error with Jotunn mod when build menu had too many categories. Thanks Zeall!

- v1.96
  - Adds new field to tool to specify in which build menu materials they appear.
  - Adds negative value support to tool index.
  - Adds piece name support to tool index.
  - Changes Infinity Hammer build menu to have flatter structure.
  - Fixes tool index not working (put always at end).

- v1.95
  - Adds new field to tools to specify in which build menu categories they appear.
  - Fixes objects with Trap component not working in blueprints or area selections.
  - Fixed for the new update.

- v1.94
  - Fixes compatibility issue with signs from Odins Kingdom mod.

- v1.93
  - Adds support for alternative objects in blueprints (chance with a group like `0.5_a`) when `Use blueprint chance` is enabled.
  - Changes blueprint loading to use the shared code of World Edit Commands mod.
  - Changes blueprints without `#Center` to be centered on `piece_bpcenterpoint` (if the config `Blueprint center piece` is empty).
  - Changes invalid terrain in a blueprint to only skip the terrain instead of failing the whole blueprint.
  - Changes blueprint comments (`# text`) and unknown sections to follow the shared format.
  - Fixes commas being replaced in the blueprint info text.
  - Adds new setting "Prefer correct tools" for the new behavior (so that people can use the old way).
  - Fixes compatibility issue with the MasterBuilderHeeler mod.

- v1.92
  - Changes commands to prefer equipping the right tool for the task.

- v1.91
  - Fixes scaling not working properly for blueprints. Thanks Zeall!
  - Fixes "Repair anything" not fixing rocks properly.
