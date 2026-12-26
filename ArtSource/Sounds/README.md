# Sound recipes

Every game sound is made by `synth.js` (plain math, no recordings, nothing to license). The game plays the results: `Assets/Resources/Sounds/*.wav`, 44.1 kHz mono.

`synthLib().render(id, option)` returns the samples. These are the options Crispy picked:

| File | Recipe | File | Recipe |
|---|---|---|---|
| Whistle | whistle d | Oops | oops f |
| PenaltyWhistle | foul e | GoodCheck | ding e |
| Horn | horn l (not picked yet) | LightCheck | tap e |
| Buzzer | buzzer a | StickCheck | crack d |
| Pass | pass h | BodyHit | thump c |
| Shot | whoosh f | Grunt | grunt g |
| Catch | catch j | Knockdown | knock b |
| Scoop | scoop i | StickDrop | clatter e |
| Net | net j | Keeper | keeper j |
| Post | post c | Dodge | dodge e |
| Bounce | bounce e | CrowdMurmur | murmur e (loops) |
| CrowdOoh | swell i | CrowdCheer | roar h |
| MenuMusic | music l (not picked yet, loops) | MenuMove, MenuPick | click c, first 0.12 s and from 0.45 s |
| Step1-4 | steps g, one step each (every 0.34 s) | Sprint1-4 | sprint g, one step each (every 0.178 s) |
