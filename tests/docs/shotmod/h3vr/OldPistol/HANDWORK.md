# Hand work

What the conversion of OldPistol could not carry over. Check each item in the game.


## OldPistol

- template G17Gen3: chosen by a part for each of its parts (magazineCatch, slideStop, trigger), its caliber, its magazine fit, a handgun with a slide
- caliber: the first game's a9_19_Parabellum is the game's RoundType_9x19mmParabellum
- fit: the first game's mGlock_9mm is the game's RC_Magazine_GPistol_9mm_FullSize. Its magazines get a fit of their own, made from it, so their rounds sit where the model holds them (a game fit keeps the template's top round). Choose the game's fit in the choices file to share it
- bound slide: _Slide (the first game's Slide)
- bound trigger: Trigger (the first game's Trigger)
- bound slideStop: Catch (the first game's SlideRelease)
- bound magazineCatch: Release (the first game's MagazineReleaseButton)
- bound turning about your own pivots (pivot): trigger, slideStop, magazineCatch
- bound well: at the first game's magazine mount (Point_Mag_MountPos), (0.0, -30.0, -10.0) mm, so a magazine goes in along the model's own well
- bound rail:_RailMount: _UnderMount (a first-game Picatinny mount underneath, the template's rail from the tables)
- motion: trigger Trigger: moves as the template's trigger, since the first game's Handgun does not say how it moves it
- motion: slideStop Catch: moves as the template's slideStop, since the first game's Handgun does not say how it moves it
- motion: magazineCatch Release: moves as the template's magazineCatch, since the first game's Handgun does not say how it moves it
- not bound: the first game's fore grip of a handgun: the support hand holds at the main grip
- dropped: its sounds: it names no audio set, so the template's sounds play
- dropped: its recoil profile: recoil follows the template
- the well's path: the first game's gun has no magazine eject point, so the template's path is kept
- the grip's turn: 22.0 degrees down from the bore, as the game's handguns hold. The template's sheet gives its own. The first game's hold point gave 25.5
- check in the game: held at its grip: the hand sits on the grip, and the gun points where the hand points. The grip point is the first game's hold point moved by a fixed step measured on guns both games have. It turns 22 degrees down from the bore, as the game's handguns hold
- check in the game: a magazine goes in along the model's well, seats, and feeds: the bolt strips the top round from where the model's magazine holds it
- check in the game: the slide's drawn travel of 50.0 mm
- check in the game: each bound part moves with its part of the template: slide, trigger, slideStop, magazineCatch
- check in the game: it fires, feeds, ejects, and holds open as the template does

## OldPistolMagazine

- template GPistol_9mm_17rd_Magazine: a magazine of RC_Magazine_GPistol_9mm_FullSize with the capacity nearest 17
- fit: the first game's mGlock_9mm is the game's RC_Magazine_GPistol_9mm_FullSize. Its magazines get a fit of their own, made from it, so their rounds sit where the model holds them (a game fit keeps the template's top round). Choose the game's fit in the choices file to share it
- stack: 3 display rounds in the model: visibleRounds 17, straight in one column, 5.00 mm a round, the top at the topmost round
- dropped: its 3 display round meshes: the game draws every round it holds, where it sits
- check in the game: the rounds drawn sit inside the model, the top one where the model shows it, and the follower rides under them
- check in the game: the magazine's root is the first game's: it sits on the gun's well point as in the first game

## OldPistolRound

- template Round_9x19mm_FMJ_115gr: a round of RoundType_9x19mmParabellum
- caliber: the first game's a9_19_Parabellum is the game's RoundType_9x19mmParabellum
- dropped: its rigid body's mass: the template round's mass is kept
- dropped: its tracer, impact sounds, and impact effects: the template's are used
- check in the game: its size against its caliber's rounds, in a magazine and in a chamber
- check in the game: the live round and the spent case

## The package

- the package's own magazine fit MagazineFit39 "OldPistol magazine" is made from RC_Magazine_GPistol_9mm_FullSize
- for a closer fit, make the template sheets of G17Gen3,GPistol_9mm_17rd_Magazine,Round_9x19mm_FMJ_115gr (tubekit.py templates --ids G17Gen3,GPistol_9mm_17rd_Magazine,Round_9x19mm_FMJ_115gr) and convert again with --sheets <their folder>
- the choices this run made are in choices.json. To change one and keep it, name a choices file in the recipe ("choices": "<file>.json"), copy them there, and edit it
