# Paul 2026-12-06 14:54Z: "give me 16px variants of the arrows AND I need something to visually represent a stable trend (in both 32 and 16 px".
# 32 px = a 16x16 grid drawn at 2x (as the sheet's other icons); 16 px = an 8x8 grid at 2x (as the game's info8 next to info).
# Stable = the flat arrow of the same family (Heroicons arrow-right): shaft plus an open head, 2 px stroke at 16, 1 px at 8.
from arrows import DOWN_RIGHT, UP_RIGHT
STABLE = [
    "................",
    "................",
    "........43......",
    ".........33.....",
    "..........33....",
    "...........33...",
    "............33..",
    "..433333333333..",
    "..222222222222..",
    "............32..",
    "...........32...",
    "..........32....",
    ".........32.....",
    "........21......",
    "................",
    "................",
]
DOWN_RIGHT_8 = [
    "........",
    ".4......",
    "..3...3.",
    "...3..3.",
    "....3.3.",
    ".....33.",
    "..33332.",
    "........",
]
UP_RIGHT_8 = [
    "........",
    "..33333.",
    ".....33.",
    "....3.3.",
    "...3..3.",
    "..3...2.",
    ".2......",
    "........",
]
STABLE_8 = [
    "........",
    "....3...",
    ".....3..",
    "......3.",
    ".433333.",
    "......2.",
    ".....2..",
    "....2...",
]
for g, n in ((STABLE, 16), (DOWN_RIGHT_8, 8), (UP_RIGHT_8, 8), (STABLE_8, 8)):
    assert len(g) == n and all(len(r) == n for r in g), g
