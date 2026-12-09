# Christmas Light Spools

A Derail Valley mod that adds spools of Christmas lights. Hang strands of lights on buildings, on the ground, or on any train car.

## Requirements

- [Unity Mod Manager](https://www.nexusmods.com/site/mods/21)
- custom_item_mod

## Items

Shops sell four spools at $400 each:

| Item | Strand |
| --- | --- |
| Thin Christmas Light Spool | Glowing rope light |
| Thick Christmas Light Spool | Rope light, four times as thick |
| Thin Christmas Bulb Spool | Twisted cord with a small bulb every 10 cm |
| Thick Christmas Bulb Spool | Twisted cord and bulbs, four times as large |

A spool never runs out.

## How to use

1. Hold a spool and click where the strand should start.
2. Move to the end point. A preview of the strand follows your aim.
3. Click again to set the end.

A strand can be up to 30 m long. Both ends must be on the same car, or both off cars. A strand cannot go around a corner or through a wall.

- **Color:** scroll while holding a spool, before the first click. Colors are cold white, warm white, red, orange, yellow, green, light blue, blue, purple, pink, and multicolor.
- **Slack:** scroll between the two clicks. Slack goes from 0 % to 50 %. At 0 % the strand is rigid and does not sag.
- **Pattern:** click a placed strand with an empty hand. Patterns are static, slow fade, blink, alternate, chase, twinkle, and wave.
- **Remove:** hit the strand with the hammer.

Placed strands are saved with the game. A strand on a car moves with the car.

## Settings

Open the mod's settings in Unity Mod Manager (Ctrl+F10):

- **Glow brightness:** 0.5 to 5, default 2.
- **Strands light up their surroundings:** off by default. Each strand then casts real light, which costs performance.

## Known limitations

- Multiplayer is not supported yet.
- The texts are in English only.

## Credits

The spool model is based on "[Cable Drum](https://sketchfab.com/3d-models/cable-drum-366b9959f9d54cfb9ceb8a9d06a53b28)" by YodhaGameStudio, licensed under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Changes: rotated, scaled to two sizes, new drum materials, and the cable is tinted at runtime with the selected light color.

## License

The code is licensed under the [MIT License](LICENSE). The spool model keeps its CC BY 4.0 license, see Credits.
