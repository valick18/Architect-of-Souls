# Stage 1 test plan (run in Unity, record PASS/FAIL in DEVLOG)

1. Console after import: 0 compile errors.
2. Self-checks: 17 PASS, 0 FAIL.
3. Play: planet visible from orbit, camera flies down to the first settlement within ~2 s.
4. 10 villagers visible, each walks on its own within 10 s, none walks into the sea.
5. Click a villager: ring + panel with unique name, age, traits. Two villagers differ in look and traits.
6. Right-click ground: villager walks there, then returns to autonomous behaviour.
7. Wheel zoom from ground to orbit and back; middle-drag and Q/E rotate; WASD pans; camera never goes under terrain.
8. Home -> planet view; buttons Planet/Region/Settlement switch smoothly.
9. Press C, click another continent, check the terrain report; create a settlement; it appears in the list and as a marker.
10. Jump between settlements via the list. Leave a settlement, return: villagers kept moving (positions changed).
11. Space pauses; 1-4 change speed; clock and sun follow speed.
12. Night falls at the settlement while it is day on the other side of the planet.
13. FPS in the bottom bar stays at 60+ with 3 settlements (30 villagers).
14. Build Windows x64: build result Succeeded, exe launches.
