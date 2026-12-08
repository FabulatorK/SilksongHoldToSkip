# Hold to Skip

A simple cutscene skip utility mod for Hollow Knight: Silksong.
Skip a cutscene by holding any button, and the same prompt applies to other long sequences that the vanilla game never lets you skip.
Required held input duration is configurable via the config file as detailed in the Settings section of this page.

[QoL mod by Vitaxses](https://thunderstore.io/c/hollow-knight-silksong/p/Vitaxses/QoL/) already covers cutscene skipping with any single button press. This mod offers an alternative that requires a committed action instead, making accidental skips less likely.

1. Press any key or button during a cutscene. A "Hold any button to skip" text prompt appears (in place of the original prompt if there is one) and a thin progress bar under it.
2. Keep holding and the progress bar fills, skipping the cutscene once complete.
3. Let go early before the bar is filled to cancel a skip.

The hold works with both keyboard and controller, and the mod has none of its own keybindings.
Holding a button before a cutscene starts is ignored.

## What becomes skippable

Ending videos, all versions of the end credits, and six in-room cutscene videos.
A skip ends each of them the same way as a full watch.

<details>
<summary>(SPOILERS) The full list of skippable items</summary>

- Each ending cutscene, and the Mr. Mushroom video that can follow the final ending.
- All versions of the end credits (card, scrolling, and Extras menu).
- The Pinstress's lesson for Needle Strike.
- The surgery scene with Yarnaby when acquiring the Witch Crest.
- The Seamstress's video (Wanderer's Cloak).
- The Farsight installation in the Bellhart house.
- The first descent of the diving bell.
- The close-up video segment during the Last Dive sequence.

</details>

## Settings

Edit `BepInEx/config/Fabulator_K.SilksongHoldToSkip.cfg` (generated after the first run). Each setting is documented in the file.

## Notes

- Built and tested on game version 1.0.30000. A day-one patch is planned for the Sea of Sorrow update, should things break. Fingers crossed.
- With `Skip Cutscenes` on in the [QoL mod by Vitaxses](https://thunderstore.io/c/hollow-knight-silksong/p/Vitaxses/QoL/), the hold prompt should show in place of QoL's instant skip. Some coverage gaps might not be fully filled.
