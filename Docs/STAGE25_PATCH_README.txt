VillageLife - Stage 25 patch v2
Unpack over the project root (replace files). Contains the previous patch plus the new work.

From the previous patch:
- Funeral: gravedigger and helpers no longer jitter; graves in 3 rows of 4 with gaps
- Click an animal to see its info (UI/AnimalPanel.cs)
- Tower house: no chimney, tower outside the roof
- Sea shore: drinking spring on land; neat log pile by the fire; dock on posts
- Metal weapons by village tech

New in v2:
- Campfire (Settlements/SettlementManager.Hearth.cs, Graphics/CampfireController.cs, SettlementData fields):
  starts unlit, a fire keeper lights it (sparks, then flames) and feeds it with logs from the stock;
  unfed it burns low, turns to embers and goes out; not tended deep at night (except winter), relit in the morning;
  rain burns it faster; cleared for good when the village grows (paved square level 3, or 40+ people and 9+ houses);
  GodToggleHearth() lets the god clear / bring it back (no button yet).
- Villagers light small fires of their own away from the village at night or in winter, or when homeless in the cold.
- Rare arson: an aggressive, unfriendly adult who hates someone (relationship <= -70) may set the enemy's house on fire;
  neighbours put it out as with any fire; a misdeed in the Good and Evil window.
- UI Toolkit fixes: default runtime theme (Resources/UI/VillageLifeTheme.tss) so scroll lists, buttons and scrollbars
  lay out correctly; buttons never squeeze into syllables; new TabBar tabs and Scroll helper (UiToolkitRoot.cs).
- Good and Evil window: real tabs, fixed card widths, clipped scroll lists, no overlapping cards.
- Storehouse and god journal windows: same fixes, storehouse groups are real tabs.

New in v3:
- Paving over the WHOLE village (not a disc by the fire): out to the farthest house / workshop, ragged edge;
  level 1 trodden earth, 2 cobbles, 3 paved stone with a kerb (benches and lanterns on the central square),
  4 the patterned main square and stone streets. Fields, pens, apiaries, pasture, cemeteries and water stay unpaved;
  paths are drawn only outside the paving; nothing grows on it.
- Windows moved to UI Toolkit: villager card (tabs Стан/Родина/Праця/Характер/Доля), diplomacy (+ campfire button),
  prayers, technologies/journal/building, goals, god powers bar, cemetery, life creation, settings, save menu,
  right-click menu, time control.

New in v4:
- Swords are bigger and brighter (bronze short sword ~0.7, iron sword ~0.95 with a steel fuller instead of the brown one
  that made it look wooden; brighter bronze and steel, a slight sheen), so the weapon named in the fight HUD is the one seen.
- People never stand inside each other (Settlements/SettlementManager.Separation.cs): standing people and every fighter
  (battles, fistfights, the god's brawls) are pushed apart after each tick; gaps 0.62, 0.95 in a fight, 1.05 between
  two fistfight opponents, 0.5 for two people talking; the god's body only pushes; never into the water.

New in v5:
- War draft per settlement (Diplomacy, god's will, "who goes to war"): village custom (default), men only, women only,
  men and women, all but children, everyone incl. children; the council may call everyone up when the enemy is much stronger.
- Prisoners: wounded losers of battles and raids are taken prisoner, bound at a stake by the captors' fire (ropes),
  fed by the captors; ransom in coins demanded from the home village; unpaid after 4 days -> forced labour (may escape);
  peace frees all prisoners; freed / escaped people walk home. Diplomacy section "Prisoners" (ransom / labour / release),
  the villager card shows the captivity and a "Free" action. Prisoners are excluded from marriage, romance and conception.
- Houses: building window section "Who is inside" (residents and workers, what they do, card / wake up / call outside)
  and the toggle "Look inside": the roof and upper walls are cut away and sleepers are shown lying inside.

Still IMGUI: HudPanel (top bar), MainMenuPanel, world overlays (thought bubbles, floating text, world map).
Not compiled here (no Unity).
