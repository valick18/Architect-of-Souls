# Development log

## Stage 1: 3D prototype (2026-11-17)

### Implemented
- Procedural spherical planet: continents, oceans, islands, mountains (ridged noise), 7 land biomes from elevation, latitude temperature and moisture; ocean sphere; 20 region chunks.
- Continuous camera: orbit, zoom, rotate, tilt, pan, focus/follow villager, three zoom levels with smooth flights, never below terrain.
- Day/night with a real sun, seasons (declination + seasonal temperature), local time in HUD, sky/ambient follow camera focus.
- Simulation clock: pause, 1x, 2x, 4x, 8x.
- Life-creation tool: pick any point, see biome, elevation, current and mean temperature, water, fertility, food, hazards, suitability score; choose species, founder count (2-20), name; validation (no water, no overlap).
- Multiple independent settlements, global list and on-planet markers, instant jump to any settlement.
- 10 villagers in the first settlement with unique names, ID, gender, age, appearance, 8 personality axes.
- Autonomous behaviour (rest/wander shaped by curiosity and diligence), right-click move orders, stop order.
- Selection, info panel, procedural walk animation, distance LOD.
- Notifications/history log. Editor menu: prepare project, Windows build, 17 automated self-checks.

### Files
37 C# files in `Assets/VillageLife/Scripts` (Core, World, Camera, Villagers, Villagers/AI, Settlements, Interaction, UI, Editor).

### Tested
- In my authoring environment no C# compiler or Unity was available, so **compilation and play-mode were NOT verified yet**. Code was reviewed against Unity 6 APIs.
- Verification to run in Unity: `Village Life -> 3. Run Self-Checks` and `Docs/STAGE1_TEST_PLAN.md`. Results will be recorded here.

### Terrain tuning (real measurement)
I ported the noise and biome code to Python and sampled 2500 random points for 3 noise offsets. First parameters gave 24% snow and 2% mountains (too cold). After tuning (lapse 0.5, pole -20 C, mountain line 55% of land height, sea bias 0.08): sea 42-70%, forest 3-12%, grassland 4-8%, mountains 0-8%, snow 4-9%, tundra 4-9%, desert 2-8%, beach 6-8%. The C# seed offset differs from the port, so in-engine numbers will vary within this range; the self-check verifies 30-80% ocean and at least 5 biomes.

### Known limitations
- Terrain resolution about 10 u per triangle edge; high-res local patches (streaming LOD) come with Stage 3 building.
- No rivers yet (lakes appear as inland depressions). Rivers planned with the water resource in Stage 3.
- Drag villager onto object, professions, needs: Stage 2. Save/load: data is serializable, UI and slots come later.
- Camera does not yet collide with buildings (no buildings exist yet).
- Portrait is a colour swatch, not a 3D render.

### Next (Stage 2)
Needs (food, water, sleep, safety, social, rest), utility AI, task queue with priorities, professions, drag-to-assign.

## Stage 3: God mode, living villages, new art (2026-11-17, in progress)

### Why villagers stood in one spot
The Stage 2 code in the archive did not compile (VillagerFactory, VillagerPanel, InteractionController and the
self-checks still used the removed Stage 1 API: `Activity`, `IdleMinutesLeft`, `Brain.IssueMoveOrder`). Unity kept
running the last compiled build, where villagers only walked to the camp. All of that is rewritten against one API.
Also every target (eating, sleeping, fleeing, delivering) was the camp point; now targets are spread
(personal sleeping spots, approach points beside trees, ring around buildings, home doors).

### Implemented
- God mode: the planet starts empty. Powers bar: Man, Woman (a woman created near a single man becomes his wife),
  Food, Wood, Harvest, Rain, Heal, Fertility, Grow children, Inspire, Plant grove, Lightning (removes wolf dens),
  order a Hut / Storehouse. Faith resource regenerates and grows with population.
- God's hand: drag a villager onto a tree / bush / dock / building site to give the job, or onto the ground to move.
- Self-organising villages: villagers without a profession choose work by what the settlement lacks; the village
  plans huts when beds are short, then a storehouse, then upgrades huts to wooden houses; builders haul wood.
- Families: courtship, marriage, pregnancy, births with inherited looks and traits, generations, ageing
  (1 year of life = 1 game day by default), old-age death, grief, homes for families, children play.
- Skills with 5 levels, Builder profession, priorities for food / wood / building, natural rain.
- New art, all procedural low-poly (no external assets needed): stylized terrain with colour variation and cliffs,
  animated transparent ocean shader, atmosphere halo, stars, clouds, wind on trees, merged grass/flowers/reeds,
  new villager models, huts, houses, storehouse, construction sites, campfire with flickering light, divine beams,
  lightning, rain particles, bloom + ACES + colour grading + vignette + SMAA, ground fog.

### Tested
- No Unity or C# compiler in my environment: compilation and play mode are NOT verified yet.
  Static checks only (stale API references, bracket balance). Run `Village Life -> 3. Run Self-Checks`.

### Not done yet
- Save/load slots, technology tree, exploration events, sound, UI Toolkit migration.

## Stage 4: civilisation, events, saves, sound (2026-11-17)

### Implemented
- Technology tree (10 techs, visible prerequisites): gathering, fishing, stone tools, construction, storage,
  farming, medicine, cooking, wells, architecture. Knowledge comes from adults, scholars studying at the fire,
  ruins found by explorers and the "Enlightenment" power. Techs speed up work and unlock storehouse, farm,
  well and the wooden-house upgrade. Panel: T.
- New professions: Scholar, Explorer, Healer. New actions: study, explore, heal, celebrate.
- Exploration discoveries: berry glades, ancient ruins (+knowledge, +faith), abandoned camps, wolf dens.
- Daily events: wolf attacks, travellers joining, good omens, epidemics, new bushes. Illness with recovery,
  healers and medicine. Chronicle of all events: J.
- New god powers: Festival (everyone dances at the fire), Enlightenment, order Farm / Well.
  Per-villager powers in the villager panel: Heal, Inspire, Find a partner (matchmaking), Grow up.
- Building panel (click a building): residents, progress, speed up, priority, rebuild hut into a house.
- Farm (renewable food source) and well (water in the village) with new models.
- Save / load: 5 slots + autosave every 2 game days, quick save F5 / quick load F9, menu F10,
  continue after restart (written by a helper engineer, files in Scripts/SaveSystem and SettlementManager.Save.cs).
- Procedural sound, no audio files: wind, birds, crickets, rain, fire, chopping, hammering, splashes,
  divine chime, thunder, births, deaths, UI clicks, calm day/night music (Scripts/Audio).

### Tested
- Still no Unity / C# compiler here: NOT compiled. Static checks pass (bracket balance, every called
  method exists, interface fully implemented). New self-checks for technologies added.

## Stage 5: civilisations meet, the god reshapes the planet, settings (2026-11-17)

### Implemented
- Contacts between settlements (explorers, size, caravans), relations -100..100, quarrels, reconciliation.
- Trade caravans (cart + porters walking the great circle), payment on the way back, technology sharing.
- Migration: overcrowded villages send young people to found colonies 100-160 units away (they inherit techs).
- Multi-level simulation: far settlements are simulated every 4th / 8th tick with larger steps.
- Global map overlay: contact lines coloured by relation, influence rings, legend with population, techs, trade.
- Planet shaping powers (new "Планета" tab): raise / lower land, lake, mountain, meteor, warming, cooling,
  moisture. Terrain edits are layered on the noise, affected regions are rebuilt, edits are saved.
  Height edits are refused near villages so nothing floats.
- God bar split into tabs: Життя, Допомога, Будівництво, Планета.
- Settings panel: volume, music, graphics toggles (post-processing, clouds, shadows, atmosphere, fog),
  quality level, rebindable keys saved between sessions.

### Tested
- Not compiled (no Unity here). Static checks pass: brackets, called members exist, no duplicate members.

## Stage 6: fast time, more interaction, new people (2026-11-17)

### Implemented
- Time: speeds up to 128x (keys 5-8), time-sliced simulation with a frame budget and real-speed display,
  skip ahead +1 h / 6 h / day (K) / week / season / year, optional stop on important events.
- Interaction: right-click context menus on villagers (go home, eat, rest, talk, celebrate, work, explore,
  study, heal, follow, blessings), on buildings and on the ground (quick powers); villagers obey orders for a
  few hours unless a need becomes critical. Thought bubbles over nearby villagers. Prayers (food, rain, healing,
  child, protection, knowledge, home) with faith rewards. Goals / achievements panel. Renaming villagers.
- New characters (CharacterBuilder): smooth-shaded stylized-realistic anatomy with stage and gender
  proportions, sculpted heads (ears, nose, eyes with iris and pupil, blinking eyelids, brows, expressive mouth),
  many hair styles, beards, grey hair for elders, period clothing (tunic, dress, apron, shawl, vest, mantle,
  headscarf, straw hat, belts, boots), articulated elbows and knees, tool props (axe, hammer, fishing rod).
  Richer procedural animation: walk with knees and arm swing, run, idle breathing, sitting, kneeling, dancing.

### Tested
- Not compiled (no Unity here). Static checks: brackets balanced, VillagerView public API unchanged,
  all CharacterBuilder / MeshBuilder calls resolve.

## Stage 7: animals, wrath, trials, prayers tab, possession (2026-11-17)

### Implemented
- 13 animal kinds (rabbit, deer, boar, wolf, bear, fox, goat, sheep, cow, horse, chicken, duck, dog) with
  procedural low-poly models and walk/run/graze/sleep/attack animation, herds, day/night, flight, predators.
- Villagers hunt (meat), tame animals (Taming tech), herd them (milk, eggs, wool), fight predators, pray.
  New professions: Hunter, Herder. Wild wolf packs and bears raid villages.
- 25 technologies in 6 tiers (hunting, taming, herding, pottery, weaving, herbalism, masonry, bronze, iron,
  writing, mathematics, astronomy, wheel, irrigation, defense ...). New buildings: pen, watchtower, workshop,
  granary, stone house (hut level 3). Food spoilage reduced by pottery and granaries.
- FIX: buildings and fields no longer sink into slopes: placed on the highest ground sample with a foundation
  reaching down to the lowest one.
- God's wrath tab: lightning on a person, meteor strike, fire, plague, drought, earthquake, send wolves or a
  bear, curse, start a trial. Harm gives "fear faith".
- Trials: wolf raids, harsh winter, drought, epidemic, storm, flood, wildfire, with objectives and rewards.
- Prayers tab (P): every praying villager, what they ask for, a quote and a button to answer.
- Possession (G): enter a villager, third-person camera, WASD / Shift / Space, R to chop, gather, fish, drink,
  carry to stock, eat, build, heal, talk, play with children.
- Many more animations: idle variants, waving, cheering, crying, cowering, coughing, walking stick for elders,
  shoulder log carrying, dance moves, praying, taming, hunting with a spear, herding with a staff, fighting.

### Tested
- Not compiled (no Unity here). Static checks: brackets balanced in all 96 files, cross-module members exist.


## Stage 8: wars, smarter settlements, betrayal and new families, civilisation paths (2026-11-17)

### Implemented
- Wars (SettlementManager.War.cs): declarations with a cause, mirrored war records, raids on each side's own
  schedule, battles from military strength (adults, bravery, aggression, health, hunters, techs, morale,
  fortifications, home advantage), deaths and wounds of fighters, heroes, loot and captured craftsmen, morale and
  war weariness. Endings: white peace with a 10-day truce, tribute for 14 days, conquest of a broken village
  (survivors, stock and knowledge go to the winner). Allies are called in (and may refuse), helpers go home when
  their friend makes peace. Map lines: war magenta, alliance blue.
- The god in a human body (possession): X attacks the person in front (may kill; the victim fights back or runs),
  Z plays a prank, V flirts / proposes / starts a secret affair. Witnesses and relatives turn against the attacker.
  Hitting a person of ANOTHER settlement is an outrage: grievance, relations drop, chance of war (75% for a murder,
  higher with an aggressive chief or old enmity, lower for allies / truce). A marriage between two settlements
  moves the bride/groom and brings the villages closer.
- Smarter settlements (SettlementManager.Council.cs): daily council elects a chief (intelligence, respect, age,
  bravery, misdeeds), the chief's character shapes policy (growth, food, defense, war, trade, science, expansion),
  the council raises work priorities itself in a crisis and lowers them again, picks research that fits the policy
  and path (the player's choice in the tech panel is kept), judges criminals (punishment or exile with Laws),
  forms alliances (old friends or a common enemy), breaks sour alliances, demands tribute from weak neighbours,
  declares war out of grievance or border disputes, sends peace envoys with gifts, seeks protection with gifts.
- Society (SettlementManager.Society.cs): pranks (hidden tools, frog in the bed, gossip, stolen food, splashing,
  scattered wood), caught or blamed on an innocent; brawls (hurt, never kill); secret affairs of unfaithful
  spouses (loyalty from friendliness, aggression, diligence, happiness), children from affairs, friends who betray
  the secret, exposure, forgiveness or divorce, free lovers marry - new families. New clans (new family name),
  adoption of orphans, coups against the chief, defectors to the enemy in war time.
- Civilisation: 7 new technologies (Diplomacy, Laws, Warfare, Fortification, Currency, Philosophy, Cartography),
  7 eras (Nomads ... Enlightenment) with celebrations, 5 development paths chosen by the council (Military, Trade,
  Wisdom, Faith, Agrarian) with lasting bonuses; the Faith path gives the god faith every day.
- Diplomacy panel (L or the button by the settlement list): chief, policy, era, path, strength, morale, weariness,
  tribute, the life of the people (pranks, affairs only the god sees, rascals, defectors), neighbours with status,
  god actions for faith: make peace (40), bless an alliance (35), sow enmity (20), command a war (30); all wars.
- Villager panel: secret lover, ex-spouse, chief, clan founder, defector, misdeeds, victories, loyalty, enemies.
- Saves: all new state is in SettlementData / VillagerData (JsonUtility), old saves load with defaults.

### Tested
- Not compiled (no Unity here). Static checks: brackets balanced in all 101 files, no duplicate members across the
  SettlementManager partials, every new call resolves to an existing member.


## Stage 9: life in a human body - collisions, swimming, fights, social actions (2026-11-17)

### Implemented (Possession/PossessionController.Combat.cs, Settlements/SettlementManager.Avatar.cs)
- Collisions while possessed: people, buildings (fields stay walkable), standing trees, campfires and animals block
  the way; the body slides along them. A high jump clears campfires and small animals.
- Swimming: water is no longer a wall. Half speed (Shift a bit faster), the body lies on the surface while moving
  and treads water when idle, swimming costs strength (Rest), thirst is quenched, at 0 strength you start to drown
  and can die. No jumping in water, strikes are weaker. Leaving the body in water puts it on the nearest shore.
  Opponents stop at the shore: swimming away is an escape.
- Fights: X strikes (cooldown, combo up to x3, weapon from the village's techs: fists, stone club, spear, bronze or
  iron sword), B blocks (80% less damage, slower walk, costs strength), Space dodges a blow. A brave or angry victim
  fights back: it chases you and hits on its own rhythm, gives up below 20 health, calms down after 30 s without
  blows, gives up the chase beyond 25 units. Family, friends and enemies at war standing near the victim join
  (up to 4 opponents). Enemies of a settlement at war attack the god's body on sight. Fight HUD with opponents'
  health bars, weapon, combo, block and swimming strength. A fistfight is reported once to the settlements.
- Animals: X near an animal hits it (dangerous ones fight back, prey flees), a killed wild animal gives meat to the
  village stock; hitting tame animals is a misdeed and angers their owners. R strokes tame animals.
- Tab menu of interactions with the person in front: joke, hug, praise, comfort, share food or give your load,
  teach a craft (skill XP), make peace, bless (heals, inspires, 20 s cooldown), gossip about a third person,
  insult (may provoke a fight), rob (witnesses, defenders, grievance between villages), call to follow you,
  challenge to a duel, court. Without a person: rest, pray, dance (people nearby cheer up), call people over.

### Tested
- Not compiled (no Unity here). Static checks: brackets balanced in all 103 files, new members declared once.


## Stage 10: wars you can see, fistfights, allied dynasties (2026-11-17)

### Implemented (Settlements/SettlementManager.Campaign.cs)
- Warbands: a raid now sends real villagers (the bravest healthy adults, 2-8, somebody always stays home). They
  leave their village, march in formation along the great circle (~1 unit per game minute, provisions keep them
  fed), stop at the enemy outskirts; the defenders rally (the bravest adults, up to the warband size + 2). Both
  sides close in and fight with Fight animations for ~45 game minutes, then the battle is resolved from the
  fighters actually there (bravery, aggression, health, weapons, morale, fortifications). Deaths among them,
  wounds, heroes, loot carried home by the survivors, captured craftsmen. Peace or a vanished enemy turns the
  warband back. Small villages without a warband fight a quick skirmish now and then (old abstract battle).
- The god in a human body: Tab -> "Повести загін на ворога" sends your village's warband to the nearest enemy;
  walk with them - within 25 units of the battle your side gets +40% strength. You can also possess a warrior
  of a marching warband and fight in the battle yourself (blows lower the enemies' health and their strength).
- Visible fistfights: brawls inside a village (pranks, betrayals) are real: the two stop, face each other and
  fight for 15-30 game minutes.
- Allies: dynastic marriages (a bride moves to the groom's village, relations +10) and joint feasts (festival
  in both villages, happiness, relations +5).
- Diplomacy panel lists the campaigns (route, warriors, phase, time left, led by the god).
- Warbands are runtime only (like caravans); a save made during a campaign keeps the warriors where they are.

### Tested
- Not compiled (no Unity here). Static checks: brackets balanced in all files.


## Stage 11: the sun as a star, a moon, nights you can see in (2026-11-17)

### Implemented
- Graphics/CelestialBodies.cs: the sun is a visible star in the sky - white-hot core, pulsing golden corona,
  wide halo, two slowly turning star spikes; warmer and redder near the horizon; hidden behind the planet;
  camera-relative like the star field (always infinitely far). Seen from orbit too.
- Moon: glowing disc with a blue halo over the night side (slow 8-day wobble), plus a bluish moonlight
  (second directional light, no shadows) that lights the ground at night.
- Brighter nights: moonlit night ambient (sky / equator / ground) and a lighter night sky; post-exposure rises at
  night near the ground (eye adaptation); campfires light a larger area (range 24, intensity 2.8).
- Settings -> Графіка -> "Яскравість ночі" slider (0 = realistic dark, 100% = clearly visible, default 65%),
  saved between sessions.
- In a human body at night a soft warm divine light follows you (range 18), scaled by the night brightness.

### Tested
- Not compiled (no Unity here). Static checks: brackets balanced in all files.


## Stage 12: readable fights, miracles in a human body, bodies and funerals, seasons, fires, roads, pastures, UI (2026-11-17)

### Implemented
- Gestures (Villagers/VillagerView.Gestures.cs): 60+ one-shot body motions blended over the procedural animation with
  a short fade, faster arms while they run, lunges / steps back / hops, and facing the target. Any system starts one
  by villager id (VillagerView.Play / Queue). Effects (Graphics/GestureFx.cs): impact sparks, dizzy stars, hearts,
  splashes, golden sparkles, anger puffs, dust. Floating texts (UI/FloatingText.cs): damage numbers, Блок, Промах ...
- Fights in a human body: X is a real blow with wind-up, impact and recovery (fists: jab, hook, uppercut or kick by
  combo; club smash, spear thrust, sword slash by the village's weapons). The victim flinches or staggers on the impact
  frame with sparks and a number. Opponents swing visibly before the blow lands; block (B held: forearms up), block
  impact, dodge and miss are shown. NPC fistfights exchange blows with reactions; FightPose is a boxer's stance.
- Pranks (Z) and romance (V) are acted out by both people: hiding tools, a frog, splashing water, whispered gossip,
  snatching food, kicking the woodpile; the victim scratches its head, jumps, shakes off the water, shakes a fist or
  shoves back; the prankster laughs and points. Flirt / blown kiss with a shy or cold answer, kisses of spouses and
  lovers (hearts), a marriage proposal on one knee followed by a hug, hugs with relatives. Every Tab action has
  gestures (joke + laughter, hug, clapping + bow, comfort, gift, teaching, handshake, blessing, gossip, insult, robbery).
  Villagers pranking each other near the camera act it out too. Talking villagers gesticulate, nod, shrug and laugh;
  idle ones stretch, yawn and scratch their heads.
- Collisions for everyone (Villagers/AI/CrowdAvoidance.cs, SettlementManager.Crowd.cs): walls of buildings (fields
  stay walkable), standing trees, the campfire and other people block every villager; the step slides around the
  obstacle. The obstacle a villager is heading for (door, site, tree, partner) never blocks it; nobody gets trapped.
- Fishing: docks stand right at the water edge facing the water (old saves are repaired on load); anglers turn to the
  water and the line runs from the rod tip to a bobber floating on the water surface (World/ShoreUtil.cs,
  Villagers/VillagerView.Fishing.cs).
- Death leaves a body (Villagers/CorpseView.cs, SettlementManager.Funeral.cs): the villager's own model falls and lies
  with closed eyes. After ~50 game minutes an adult (a relative if possible) carries it across the shoulders to the
  cemetery (fenced at the edge of the village at the first death), digs a grave while family and friends gather and
  mourn, and buries it: a cross, or a stone with masonry, flowers for a few days. Bodies and graves are saved.
- Resurrection: god power "Воскресіння" (tab Життя, 45 faith, click near a body) or a miracle in a human body.
- Miracles in a human body (H, then click or 1-7): heal, lightning, resurrection, a child's blessing, fire, bread from
  the sky, calm. Witnesses react (SettlementManager.Miracles.cs): kind miracles make them kneel and worship, gasp or
  cheer, a resurrection also scares some away; lightning and fire scatter the timid, make others pray for mercy, and
  brave relatives / friends of the victim attack the god's body. Faith and opinions change accordingly.
- Seasons (World/SeasonSystem.cs): grass and leaves blend through the year (fresh spring green, summer, orange / red /
  yellow autumn crowns and dry grass, snow on ground and trees in winter, weaker near the equator), snowfall around the
  camera in winter, a notification for every new season. Cached material swaps, 32 steps per year.
- Fire (God/Wrath.cs, Buildings/BuildingView.Fire.cs): flames climb the walls and the roof (no more "hearth" at the
  foot of the house), embers, a billowing smoke column; the building chars and sags while it burns and then burns down
  to a charred frame (BuildingData.Burned): residents lose their home, the villagers clear the ruins (first 30% of the
  rebuild) and build it anew. Meteors set nearby buildings on fire instead of squashing them.
- Pastures (SettlementManager.Works.cs): a fenced pasture with hay and a trough at the edge of every village that keeps
  animals; tame animals graze there by day and sleep in the pen (or the pasture) at night; herders lead them there.
- Roads: dirt paths (cobbles with masonry) from the campfire to every finished building, the well, the water, the
  dock, the cemetery and the pasture, and long roads to allies and trade partners; rebuilt when something new appears.
- UI: every window can be closed (✕) and reopened from the new "Вікна" menu in the top bar (remembered between
  sessions); thought bubbles never draw over a window; panels are more opaque. Toasts and journal lines with a place
  (◎) fly the camera to the event (a person is followed). New main menu at startup (turning planet, stars, glowing
  title, Continue / New world / Saves / Settings / Quit).
- In a human body the camera no longer enters houses (ray vs building cylinders), so walls are not seen from inside.

### Tested
- Not compiled (no Unity here). Static checks: brackets balanced in all files, no duplicate members across partials.


## Stage 13: new buildings, house looks, burials always, cemeteries, readable texts, steady interaction (2026-11-17)

### Implemented
- Buildings never look see-through: every building mesh is two-sided (MeshBuilder.TwoSided), roofs and gables from below,
  from the side or close up in a human body are solid and cast shadows.
- Four looks of every home (Graphics/AssetLibrary.Variants.cs): huts (whitewashed with a blue band and flowers, reed roof
  with a woodpile, sod roof with a bench and a wattle fence), wooden houses (red roof and a porch, a whitewashed
  "мазанка" with blue shutters and sunflowers, a shingle roof with a shed and a rain barrel), stone houses (sandstone
  with flower boxes and a fence, slate roof with a corner tower, whitewashed with a green roof). Picked from the id.
- New buildings (BuildingType Shrine, Smithy, Tavern, Barn - appended, old saves load): shrine (faith every day, prayers
  +60%), smithy (all work +8%, bronze or iron), tavern (happiness and company every day, cooking), barn (+8 animals on
  the pasture, taming or herding). The council builds them; the god can order them in the new tab "Споруди".
- Herds: the pasture grows up to three times (+30% radius each) when there are more animals than room, if there is
  space; a second and third pen are built for big herds.
- Burials always happen (SettlementManager.Funeral.cs): a cemetery is searched ever wider around the village; each holds
  16 graves and a new cemetery is laid out when all are full (SettlementData.MoreCemeteries, GraveData.Yard); a grave
  plot is reserved per body; after 4 game hours anyone able (teens too, hungry or scared) takes the body; one busy
  undertaker no longer blocks the other bodies. Roads lead to the gate of every cemetery.
- Cemetery look (Graphics/AssetLibrary.Cemetery.cs, CemeteryView): stone posts and a picket fence, a roofed gate with a
  cross facing the village, a gravel path, a tree, a memorial cross, a bench, lanterns; mounds (stone border with masonry),
  wooden crosses, roofed crosses, headstones, stone crosses, obelisks; flowers and candles on fresh graves.
- Texts never pile up (UI/ScreenLabelLayout.cs): speech bubbles are laid out nearest first and lifted with a leader line,
  floating texts and settlement markers avoid each other and every window.
- News lines: in a human body they move to the top centre (below the fight box) and never cover the prompt, the needs
  card or the action windows (the possession HUD is a UI area now); in god mode they stay above the bottom panels.
  The miracle list opens next to the interaction window instead of on top of it.
- Steady interaction: the current target keeps extra reach, so people walking past no longer switch the prompt; while
  the Tab window is open the person in it stays the target.
- Main menu: only the title and the control buttons (Continue / New world / Load / Settings / Quit); every other window,
  label and HUD is hidden while it is open.
- Miracles in a human body: + rain, abundant harvest, sermon (listeners kneel, nod, worship or shrug), tame a wild beast;
  keys 1-9 and 0. New gestures: dance (festivals), hammer (by the smithy), toast (tavern), preach, pet (stroking animals);
  idle people pray at the shrine and raise a cup by the tavern.
- Overlapping texts in the speech bubbles and floating texts never cover windows.

### Tested
- Not compiled (no Unity here). Static checks: brackets balanced in all 126 files, every new member declared once.


## Stage 14: survival and settling - funerals, fire, quarries, felled trees, abandoned villages, meteors (2026-11-17)

### Implemented
- Funerals (SettlementManager.Funeral.cs, CorpseView): two pallbearers fetch the body, lay it into a coffin and carry it
  on their shoulders (no more body floating in the air); the whole village (up to 24, family and friends first) walks
  to the grave and stands around it: relatives mourn on their knees, friends pray, others bow or nod; enemies of the
  dead stay away and rejoice. The bearers dig, the coffin is lowered into the pit, then the grave is closed.
- No more walking on the knees: kneeling gestures (worship, prayer, mourning, proposal, petting) end as soon as the body
  moves, and witnesses of a miracle / resurrection, sermon listeners and mourners stand still while they kneel
  (VillagerData.HoldUntil, the brain waits).
- Animals by pens (AnimalBrain / AnimalManager): every finished pen is used, each kind of tame animal gets its own pen
  (big herds 10 per pen), by day each kind grazes in its own sector of the pasture; a pen is built for every kind.
- Trees (ResourceNodeView, ResourceNode.Felled/Growth): the first cut fells the tree (it falls over), the stump stays
  with a pile of logs that shrinks as they are carried away, then a sapling grows into a full tree in ~8 days.
- Stone (ResourceType.Stone, Stockpile.Stone, profession Miner): stone outcrops in the wild and a quarry next to every
  village of 4+; villagers quarry by need; stone houses need 10 stone. Context menu "добувати камінь".
- Fire (SettlementManager.Survival.cs): the god's fire (or the fire miracle on the person in front) sets a person
  ablaze: flames on the body, panic, running to the water; burns hurt and can kill; water, rain or people beating the
  flames down put it out. Villagers fight house fires: the brave ones run in, throw water, and save the house if enough
  of them help in time (a well nearby and rain help); too late and it burns down as before.
- The god in a human body can now do what people do: carry a body in a coffin to the cemetery and bury it (R; Tab to put
  the coffin down), throw water on a fire (hold R), beat out the flames on a burning person (R), quarry stone.
- Words that fit the situation (ThoughtBubbles): "Вовки! Тікаймо!" only with real wolves near (a bear, another beast,
  a fire or the god's wrath each have their own cries), worries without a cause are quiet, grief only for a relative
  lying dead, building words name the building, burning and funeral words.
- Abandoned settlements (SettlementManager.Abandoned.cs): neighbours plunder the stores, houses fall into ruin, a crowded
  neighbour may send a family to move in, the ruins vanish after a while. In the settlement list an empty village has
  a ✕ button: a huge meteor falls on it and wipes it off the planet.
- Meteors (Graphics/MeteorFx.cs): every meteor now falls from the sky with a fiery trail, then flash, shock ring,
  debris and dust; the crater, damage and fires happen at the impact.

### Tested
- Not compiled (no Unity here). Static checks: brackets balanced in all 129 files, every new member declared once.


## Stage 15: clean HUD in a human body, the god's orders first, water, crosses, raising the buried (2026-11-17)

### Fixed / implemented
- Bottom of the screen in a human body: the god's power bar, its tabs, the life-creation panel, the settlement list,
  the map markers and the god-mode hint line are hidden; the prompt, the hint line, the status line (weapon) and
  short messages sit on panels. Top bar: the info line had no room ("Населе..."): prayers, technologies and the
  chronicle moved to the "Вікна" menu (and P / T / J), the line shrinks its font when needed.
- The god's orders come first, always: direct orders are never refused or cancelled because of hunger, thirst,
  tiredness or fear; a right-click move is an order too; a task given by dragging (tree, bush, quarry, building site)
  is done before anything else (only on the brink of death from hunger / thirst the villager eats or drinks first and
  goes back). Buildings ordered by the god get builders first.
- No thirst deadlock: with no spring or well in reach villagers walk to the nearest lake / sea shore and drink there,
  so they can finish the well.
- Funerals: the pallbearers hold the coffin on their shoulders with both hands up all the way to the grave; everybody
  at the grave grieves (relatives and friends weep, the others weep, pray or bow), tears; mourners say words of
  farewell (by closeness), on the way they say they are going to the funeral.
- Cemetery: a cross on every grave (wooden, roofed wooden, stone cross, headstone with a cross), 25% larger.
- Raising the buried: graves keep the person; "Воскресіння" (god power, click by the grave) or the miracle in a human
  body by the grave opens it, the person rises, the grave stays open and empty. Graves dug before stage 15 cannot.
- Words that fit: love lines only when the loved one is near (names never in a broken case), "Як там ...?" only when
  apart, chatter without names, "Дякую, Творце!" only after answered prayers, idle people say nothing without a reason.

### Tested
- Not compiled (no Unity here). Static checks: brackets balanced in all files, every new member declared once.


## Stage 16: four pallbearers and a procession, the cemetery window, hint settings (2026-11-17)

- Funerals: four pallbearers (the leader and three helpers), one at each corner of the coffin; the coffin lies on the
  shoulders beside the leader's head (never over a head); they start only when everybody holds a corner; the village
  walks two by two behind the coffin and gathers around the grave when it arrives. All bearers are released after the
  burial.
- Cemetery window (UI/CemeteryPanel.cs): click a cemetery in god mode: everybody buried there (newest first), age,
  cause of death, day of the burial; "Воскресити" for faith (graves from stage 15 on). Hover text on cemeteries.
- Hint settings (UI/HintSettings.cs, Settings -> "Підказки"): bottom / top / left / right / off and compact hints
  (default: compact). Applies to the god-mode hint line and the hints in a human body; in compact mode the prompt is
  smaller and only shown when there is something to do.
- Not compiled here (no Unity); brackets balanced in all 131 files, new members declared once.


## Stage 17: polish of every mechanic - building piece by piece, graves dug first, lightning anywhere, real terrain editing, comet meteors, icons and locks (2026-11-18)

- Construction (Graphics/ConstructionMesh.cs, BuildingView): every model is split into its pieces (logs, planks, stones,
  posts, roof sheets) and laid from the ground up in courses, going round the house; the newest piece is lowered into
  place; poles and a walkway follow the height reached; the scaffold disappears with a puff of dust when it is done.
- Funerals (SettlementManager.Funeral.cs, Graphics/GravePitView.cs): when the bearers are called a gravedigger goes ahead
  with a spade to the reserved plot and digs (open pit grows, heap of earth beside it, spade stuck in the heap when
  ready); a procession that arrives early waits while two bearers help dig; the coffin is lowered into the pit, then
  the grave is filled from the heap. The plot is no longer re-reserved on the way (no grave swapping).
- Lightning (SettlementManager.Stage17.cs): one bolt that hits the closest thing at the point: a person (wound / death,
  clothes may catch fire, fear faith), an animal, a building (fire), a wolf den (wolves leave), a tree (felled, burning),
  a rock (split, easy to quarry), water (stunned fish) or the ground. The miracle in a human body hits whatever is in front.
- Terrain (GodPowers, World/PlanetEdits.cs, World/TerrainFollower.cs): no more refusals near villages; trees, rocks,
  dens, cemeteries, pastures, the campfire and scenery stay on the new ground (buildings refit themselves); only water
  over houses is refused. New flatten edit kind (plateau weight) and power "Вирівняти землю". Lakes are flatten edits to
  -2.4 with a radius growing on high ground, so they always fill; the nearest village gets a fishing spot and a spring.
  Planet chunks 80 -> 96 cells per edge.
- Meteor (Graphics/MeteorFx.cs, VL_Glow _UvMode): white-hot core, orange coma, two TrailRenderer tails, a spark particle
  system, burning fragments with their own tails, smoke puffs, flickering light; impact fireball, embers, smoke column.
- Animals (AnimalBrain, AnimalManager): wild animals keep out of inhabited villages (1.6 x radius), leave if they stray
  in, herd mates keep their own place round the leader, herds spawn around (not in) villages; tame animals without a pen
  graze at the edge of the village, each kind on its own spot.
- UI (UI/Icons.cs, UI/PowerLocks.cs): procedural anti-aliased icons for every god power, miracle, command, need, skill,
  profession and resource; painted villager portraits; buttons locked by a missing technology (buildings, taming,
  herders) are grey with a padlock and explain why on hover (UiTooltip) instead of a message after the click.
- Villagers (UtilityScorer): stores filled for winter in autumn (food and firewood), rest under a roof in rain / at night,
  eat before going to work hungry, no work near wolf dens unless brave, no far trips in the dark.
- People: spade for digging graves, pickaxe in the quarry (CharacterBuilder, VillagerView).
- Not compiled here (no Unity); brackets balanced in all files.


## Stage 18: food economy, crops, crafts, bees, birds, money and trade, justice and the god's hand in fates (2026-11-18)

- Food (Economy/Food.cs, Stockpile): 22 FoodKinds (wheat, rice, flour, bread, potato, carrot, cabbage, beet, onion,
  fruit, berries, meat, fish, milk, cheese, eggs, honey, smoked meat / fish, dried fruit, jam, butter) with nourishment,
  spoilage, base price and group; Stockpile.Goods (+ the old five fields), Money; eating takes what spoils first.
- Fields (SettlementManager.Food.cs, FieldView, AssetLibrary.FarmPlot/CropPlant): every field grows one CropKind,
  chosen by need, climate, water, season, variety and technology (or by the god in the right-click menu, locked crops
  explain why); stages: ploughing and sowing by a farmer at the field, sprouts, growth, ripening, ready (villagers
  harvest it as work, the harvest goes to its own kind via ResourceNode.Crop / VillagerData.CarryCrop), stubble.
  Frost kills tender crops; apiaries within 40 add 20%.
- Workshops (Windmill, Bakery, Dairy, Smokehouse, Apiary, Pantry; GodPower tab "Господарство"; new techs): a worker
  walks to the door and works (gesture); wheat -> flour -> bread, milk -> cheese/butter, meat/fish -> smoked, fruit ->
  dried, berries -> jam, flowers -> honey; windmill sails turn, chimneys smoke, bees fly between hives and flower fields.
- Storehouse: built early by the council; StoreGoodsView shows every kind as props (one stack per 6 units); the basket by
  the fire disappears; StorePanel: per kind picture, units, eaten / produced / sold per day, winter share; categories.
- Ledger and reserve: daily spoilage, consumption estimate, production, sales; WinterReserve by season; Sellable keeps it.
- Trade: caravans (24 units) sell surplus the partner pays well for (PriceAt: scarcity and hunger), payment in coins
  (barter when the partner has none), hungry villages send coins and buy food; daily small income; ledgers of money.
- Birds (BirdSystem): sparrows, crows, storks, gulls fly over the village near the camera, glide, some land and leave.
- Justice (SettlementManager.Justice.cs): 6 misdeeds -> exile, 11 with laws -> death, carried out a day later; exiles
  join a neighbour (relations, distance, record) or found a new settlement. The god (villager card -> «Доля»): pardon /
  protect for 10 days, sentence (within the hour), crown a leader, move to a neighbour, teach, good or bad name,
  reconcile with the worst enemy, illness; others react by their bond. Life story (History) and the god's journal.
- Not done yet: path finding, lakes above sea level, rivers, UI Toolkit, new sounds, better animal models, water mill,
  grapes and wine, icons in the tech / diplomacy windows.
- Not compiled here (no Unity); brackets balanced in all files, new members declared once.


## Stage 19: meteors wipe everything out, settlements protected again, path finding, sounds, more icons (2026-11-18)

- Meteor and meteor strike (SettlementManager.Meteor.cs): no crater any more. Inside the radius (9 / 14) people die
  and leave no body (no funeral), animals die, every building is removed for good (fire, view, workers, homes,
  field / well node), trees, bushes, rocks, springs and fishing spots are removed (SettlementRuntime.RemoveNode),
  wolf dens, unburied bodies and whole cemeteries touched by it vanish (yards renumbered, plots released), all scenery
  is destroyed; a scorch mark stays for a few minutes; people around are terrified (fear faith).
- Terrain: height edits are refused again inside settlements (radius x 1.3 + 0.6 x edit radius) and over buildings;
  around villages scenery still follows the ground (TerrainFollower).
- Path finding (Villagers/AI/Pathfinder.cs): A* on a 1.1-unit grid (up to 56 x 56) in the tangent plane, obstacles from
  SettlementManager (house walls, standing trees, the campfire) and water, line-of-sight smoothing, long trips in 55-unit
  legs, 3 plans per frame; VillagerBrain.Move walks to the next waypoint, the crowd resolver still keeps people apart.
- Sounds (ProceduralAudio): Dig (graves, fields), StoneKnock (stone pieces laid), Whoosh (falling comet), Crackle
  (lightning in trees and roofs).
- Icons: every technology in the tech window (padlock while out of reach); the interaction menu in a human body.
- Not compiled here (no Unity); brackets balanced in all files.


## Stage 20: cemetery, construction, terrain, lightning and walking fixes (2026-11-18)

- Cemetery (CemeteryView, AssetLibrary.StoneGrave): scenery and resource nodes inside the fence are removed when a
  cemetery view is built (also for old saves); graves in four rows (x = ±1.4, ±3.0) on both sides of one smooth gravel
  path mesh that follows the ground to the memorial cross at the far end; every grave is stone: a kerb sunk 0.33 into
  the ground (the slope never covers it), a bed of gravel or grass, a stone cross / headstone at the head facing the gate.
- Funerals: the pit is created with the grave's frame (CemeteryView.Forward), the coffin is aligned with it
  (CorpseRecord.HeadingDeg) when it is put down by the grave and while it is lowered.
- Construction: no scaffold any more (pieces are still laid one by one).
- Ground: Planet.TryGetGround only accepts the planet chunks' colliders (RaycastNonAlloc + IsTerrain), so trees,
  rocks and houses no longer stand on their own colliders and nothing hangs in the air after a terrain edit.
- Lightning: strikes exactly the clicked point; only a person within 1.5, an animal within 1.5, a building whose
  footprint holds the point, a den, a tree or rock within 1.3 is hit. In a human body the miracle asks for a left
  click on the ground (up to 60 steps; Esc cancels).
- Walking: routes are kept while a moving goal shifts less than 3 units (re-planned every 2 s), waypoints count as
  reached at 1 unit, a walker that makes no progress for 1.5 s walks straight for 2.5 s; no more twitching between plans.
- Not compiled here (no Unity); brackets balanced in all files.


## Stage 21: real faces on the cards, old age, lakes in the hills and rivers, water mill and wine, rule over a village (2026-11-18)

- Portraits (UI/PortraitStudio.cs): the villager's own model is built in a hidden studio (layer 31, far below the
  planet, two lamps) and photographed into a RenderTexture by a camera that sees only that layer; one per frame,
  re-taken when the age stage, profession, illness or look changes; at most 48 kept. The painted portrait is the fallback.
- Old age (CharacterBuilder, VillagerView): white hair, duller skin, 6 cm shorter, forehead lines, crow's feet, bags
  under the eyes and nasolabial folds; a clearly bent back, head forward, rounded shoulders, bent knees.
- Water above sea level (TerrainEdit.KindLake, PlanetData.WaterLevelAt / IsWater / Sample.WaterLevel, World/LakeWater.cs):
  a lake on high ground keeps its surface just below its lowest bank; rivers ("Прокласти річку"): steepest way down
  with momentum, a channel (flatten edits) with water (lake edits) 0.9 above the bed, ends at the sea / a lake or in a
  pond, stops before settlements; all water discs in one double-sided mesh with the ocean material, rebuilt on terrain
  change. Fields within 14 of water grow 15% faster and give 25% more.
- Grapes (CropKind.Grapes, FoodKind.Grapes / Wine, techs Viticulture, Winemaking, Waterwheel): vineyards with vines on
  stakes, a winery (grapes -> wine), a water mill by water (wheat -> flour, faster) with a turning paddle wheel.
- Diplomacy window: icons on the god's buttons; "Воля бога над поселенням": law (mild / usual / harsh changes exile
  and death thresholds), work priority, taking in exiles, peace with all neighbours, a feast, choosing a new leader.
- Caravans (Caravan.LoadMinutes, CaravanView): carts stand 45 game minutes loading; the real goods (sacks, crates,
  cheese, barrels, logs) appear one by one; at the partner they are unloaded and the payment is loaded; porters bend.
- Not done: UI Toolkit (the whole UI is IMGUI), new animal models.
- Not compiled here (no Unity); brackets and switch labels checked in all files.


## Stage 22: better animal models, UI Toolkit foundation (2026-11-18)

- Animals (AnimalModels): smooth shading (BuildSmooth) for bodies, heads, legs, tails and birds; denser ellipsoids;
  a rump and a chest; eyes with a white (amber for wolves and foxes), a dark iris and a catch-light; brow ridges and
  nostrils; legs with a muscled thigh, a knee and a slim shank; hooves (tapered) for grazers, round paws for wolves,
  foxes, bears, dogs and rabbits.
- UI Toolkit (UI/Toolkit/UiToolkitRoot.cs): one UIDocument with run-time PanelSettings (scale with screen, 1080 p
  reference, built-in font), registered with UiBlocker (Pick under the pointer), helpers for windows, rows, labels,
  buttons with icons and toggle state. Moved: the storehouse window (StorePanel) and the god's journal (GodJournalPanel).
  The other windows are still IMGUI and will be moved one by one.
- Not compiled here (no Unity); brackets checked in all files.


## Stage 23: walls and fences, one family per home, babies, good and evil, youth, resettling (2026-11-19)

- Walking: houses are entered and left only through the door; fences of pens, the pasture and cemeteries are
  walls with gates (path finder and crowd resolver); babies never push anyone.
- Homes: at most 5 people (a husband, a wife, their children). Married couples and grown-up children build their
  own house, the parents help first; no conception in a full house; orphans with no close kin are adopted by a
  family with room.
- Babies: for the first day a newborn rides swaddled in a sling on the mother's shoulder (father or a nurse if needed).
- Window «Добро і зло» (U): kindest and most wicked people; bless, punish, lightning, rejuvenate, pardon.
- Card → «Доля»: rejuvenate (-15 years), bless, punish, move to a chosen place, found a new settlement there.
- Not compiled here (no Unity).


## Stage 24: clean building ground, the village square, swimming, villages on the water, fields, migration (2026-11-19)

- Built ground: trees, bushes and rocks never stay in a house, a field, on the square, in a cemetery, the pasture
  or on a deck (hourly ClearBuiltGround; god-planted groves and bushes avoid built ground). Building sites may be
  laid over trees and bushes: the villagers fell them first (wood to the stock), the work waits (BuildingData.Blockers).
- The square (SettlementManager.Plaza): 1 trodden earth without grass, 2 stone paving and stone paths, 3 paved rings,
  kerb, benches and lanterns, 4 the main square with a pattern, flower beds and 8 lanterns. Never under a building.
- Swimming: Planet.TryGetGround clamps the sea bottom to the sea surface, so people walked on the sea; now in deep
  water (PlanetData.WaterDepth) they are drawn swimming at the surface and swim to the shore by themselves.
  Possession: you swim only where the water is deep and its surface is above the rendered ground (no more swimming
  along the beach); lakes in the hills are swum at their own level.
- Villages on the water: founded over shallow water (up to 7 deep, shore within 45): a deck on stilts round the fire,
  a pier to the shore, houses on stilts with footbridges (World/Walkways: decks count as land for walking and
  building; fields, pens, wells, windmills, apiaries and barns stay on land).
- Fields are squares people walk round (the farmer goes in); the god's body is kept off fences and fields too.
- A mother with a baby is never taken on a war campaign or to defend the village.
- Families move to another village on their own (unhappy, homeless, hungry; to relatives, a free house, a richer
  or friendlier village; never to an enemy).
- Right-click menu of a person: move to a chosen place, found a new settlement there (land or shallows), rejuvenate.
- Not compiled here (no Unity).
