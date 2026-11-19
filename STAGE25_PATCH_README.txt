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

Still IMGUI: HudPanel (top bar), MainMenuPanel, world overlays (thought bubbles, floating text, world map).
Not compiled here (no Unity).
