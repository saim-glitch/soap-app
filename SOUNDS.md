# Sound list

Every sound in the game is looked up by file name. Until a real recording exists,
the game generates a placeholder for that name in code (`Assets/Scripts/Feel/ProceduralAudio.cs`),
so the project is never silent.

**To replace a sound:** record it, name the file exactly as in the tables below
(any format Unity imports: `.wav` is best), and put it in

```
Assets/Resources/Audio/
```

A file found there always wins over the generated placeholder. Nothing else needs to change.

## Recording notes

- 44.1 kHz or 48 kHz, mono, 16 bit or better. Record close and dry (no room echo).
- Leave no silence at the start of a file. The game plays the sound on the same frame as the cut,
  so 20 ms of silence is 20 ms of delay.
- Normalise to about -3 dB peak. The game sets the levels.
- The game changes pitch by up to 8 % on every play and never plays the same file twice in a row,
  so the numbered files in a group should be different takes of the same action, not copies.
- **Loops** (`*_loop`) must loop without a click: cut on zero crossings or crossfade the ends.
  Length 2 to 4 seconds. In the Unity import settings turn on **Loop**.
- Import settings for short sounds: Load Type **Decompress On Load**, Preload Audio Data on.
  For the ambience loop: **Compressed In Memory** (Vorbis, quality about 60 %).

## Soap sound families

Each soap uses one family (set in `Assets/Resources/Data/soaps.json`, field `soundFamily`).
Each family has 10 files: 1 scrape loop, 4 snaps, 3 drops, 2 slides.

| Family | Used by (Phase 1) | Character to record |
| --- | --- | --- |
| `creamy` | Classic White, Lavender Swirl, Rainbow Layer Cake | Soft, dense bar soap. Low, smooth, buttery scrape. Dull, rounded snaps. |
| `dry_crunchy` | Honeycomb Crunch | Dried out, brittle soap. Gritty, crackling scrape. Sharp, snappy breaks. |
| `foamy` | Mint Jelly | Wet, squishy, bubbly soap. Soft, squeaky scrape with a little fizz. Wet pops. |
| `glassy` | (none yet: kept for glycerin and glass soaps in a later phase) | Hard, clear soap. Thin, high scrape. Clean, bright clicks. |

### What each kind of file is for

| Kind | When it plays | What to record |
| --- | --- | --- |
| `<family>_scrape_loop` | The whole time the blade is cutting. Volume follows how much soap is being cut, pitch follows blade speed. | 2 to 4 s of one steady, even scrape along the soap. No start or end, no bumps. |
| `<family>_snap_01` to `_04` | Each time a layer piece or a cube breaks off. | One short break each, 60 to 150 ms. Four different takes. |
| `<family>_drop_01` to `_03` | When a curl or cube lands on the table. | One soft landing each, 100 to 250 ms. Three different takes. |
| `<family>_slide_01` to `_02` | When a piece slides or rolls after landing. | A short slide on a smooth surface, 200 to 400 ms. Two takes. |

### Full file list for the families (40 files)

| creamy | dry_crunchy | foamy | glassy |
| --- | --- | --- | --- |
| `creamy_scrape_loop` | `dry_crunchy_scrape_loop` | `foamy_scrape_loop` | `glassy_scrape_loop` |
| `creamy_snap_01` | `dry_crunchy_snap_01` | `foamy_snap_01` | `glassy_snap_01` |
| `creamy_snap_02` | `dry_crunchy_snap_02` | `foamy_snap_02` | `glassy_snap_02` |
| `creamy_snap_03` | `dry_crunchy_snap_03` | `foamy_snap_03` | `glassy_snap_03` |
| `creamy_snap_04` | `dry_crunchy_snap_04` | `foamy_snap_04` | `glassy_snap_04` |
| `creamy_drop_01` | `dry_crunchy_drop_01` | `foamy_drop_01` | `glassy_drop_01` |
| `creamy_drop_02` | `dry_crunchy_drop_02` | `foamy_drop_02` | `glassy_drop_02` |
| `creamy_drop_03` | `dry_crunchy_drop_03` | `foamy_drop_03` | `glassy_drop_03` |
| `creamy_slide_01` | `dry_crunchy_slide_01` | `foamy_slide_01` | `glassy_slide_01` |
| `creamy_slide_02` | `dry_crunchy_slide_02` | `foamy_slide_02` | `glassy_slide_02` |

## Global sounds (14 files)

| File name | When it plays | What to record or make |
| --- | --- | --- |
| `ui_tap` | Any button press. | A soft, short tap or bubble pop. About 50 ms. |
| `ui_coin_tick` | Each coin that lands in the coin counter. | A light, bright coin tick. About 60 ms. |
| `ui_rollup_tick` | Each step while the reward number counts up. | A very short, quiet tick. About 30 ms. |
| `ui_star_01` | First star on the results screen. | A gentle bell note. |
| `ui_star_02` | Second star. | The same bell, one step higher. |
| `ui_star_03` | Third star. | The same bell, higher again, a little longer. |
| `ui_whoosh` | Panels sliding in and out. | A soft air whoosh. About 250 ms. |
| `chime_perfect_layer` | A layer is finished perfectly flat. | A warm two note chime. About 600 ms. |
| `flow_full` | The Flow meter fills up. | A rising, glassy swell. About 700 ms. |
| `flow_shimmer_loop` | The whole time the player is in the Flow state. | A quiet, airy shimmer. Seamless loop, 3 to 4 s. |
| `final_cut_whoosh` | The slow motion final cut. | A deep, slow whoosh that fades out. About 900 ms. |
| `prize_reveal_fanfare` | The hidden figure rises and spins. | A short, soft, happy reveal. About 1.5 s. Not loud: this is a relaxing game. |
| `confetti_pop` | Confetti at the end of a level. | A soft paper pop with a sprinkle tail. About 400 ms. |
| `amb_spa_loop` | Background of the spa bathroom world. | Calm room tone with soft water drips. Seamless loop, 20 to 40 s. |

## Adding a new family or sound later

1. Add the family (or the global name) to `Assets/Resources/Data/soundsets.json`.
2. Point a soap at it with `soundFamily` in `soaps.json`.
3. Drop the recordings in `Assets/Resources/Audio/`.

If a name has no recording, the game still generates a placeholder from the name:

- `<family>_scrape_loop`, `<family>_snap_NN`, `<family>_drop_NN` and `<family>_slide_NN` get the matching
  kind of placeholder. The four built in family names have their own character; a new family name
  gets a neutral one.
- A name starting with `amb_` gets a calm ambience loop.
- Any other unknown name gets a soft, neutral click, so a typing mistake in a data file can be heard but does no harm.
