# Screen comparison: does the normal game still look the same?

Run it before merging anything that touches project settings, shared shaders or the drawing mode. It photographs 69 screens (menu, map at every zoom and
with every layer, every window, the drawer, the hover cards) from one save, always at the same moment, and compares two sets dot by dot.

    export GODOT=/path/to/Godot_v4.7.1-stable_mono_linux.x86_64      # apt-get install -y mesa-vulkan-drivers xvfb
    git worktree add /tmp/before origin/main && dotnet build /tmp/before/godot && dotnet build godot
    $GODOT --headless --path /tmp/before/godot --import; $GODOT --headless --path godot --import
    REPO=/tmp/before tools/screen-compare/shoot.sh /tmp/shots-before
    tools/screen-compare/shoot.sh /tmp/shots-after                    # add 3024x1898 for the size of Paul's Mac
    python3 tools/screen-compare/compare.py /tmp/shots-before /tmp/shots-after /tmp/shots-diff

`shoot.sh` fails when an option found nothing, `compare.py` when two screens of one set are the same picture: then a line of `screens.txt` does not show what
its name says.

The same version twice in the same mode gives 0 dots everywhere. So between two versions in one mode **every** difference comes from the change: look at each.
Between two modes some dots of the galaxy's dither and some edges of slanted lines differ, because each rounds in its own way: put `LIMIT=0.003` in front
of `compare.py` there. `MODE=gl_compatibility` draws in the older mode, `LIST=` takes a shorter list of screens.
