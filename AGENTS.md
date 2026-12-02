# Architect of Souls (VillageLife_Project) — Agent Quality Rules

## 0. Базовые законы работы, общения и глубины анализа (Обязательно)
- **0.1. Строгость, прямота и критическая проверка запроса:** правда без сглаживания углов; перед крупной работой проверять сам запрос на двусмысленность, противоречия и «эффект якоря».
- **0.2. «Вопрос или сомнение» ≠ «Команда бежать делать»:** на вопросы/сомнения без прямой команды отвечать строго по сути, НЕ править файлы на ходу, предложить следующий шаг и ждать подтверждения.
- **0.3. Запрет на поверхностный 30-секундный ресёрч** на стратегических/фундаментальных задачах: согласовать угол исследования (при необходимости напомнить `/boost`), проводить многоступенчатое исследование и отделять проверенные факты от гипотез.
- **0.4. Авторский контроль («делает ИИ — решает пользователь»):** геймдизайн, арт, баланс и развилки утверждает только пользователь.
- **0.5. Авто-режим `Grill-Me` и планирования перед реализацией** для любых комплексных задач (>5 мин или высокая цена ошибки): разведка фактов → пошаговый опрос (3–5 вопросов, напоминание `/grill-me` и `/boost`) → конкретный план с файлами, рисками и проверкой → ждать «Ок».

## 1. Visual & 3D Asset Quality (Blender 5.3 Pipeline)
- **Blender path**: `C:\Program Files\Blender Foundation\Blender 5.3\blender.exe`
- Prefer **Blender-generated `.fbx` models** exported to `Assets/VillageLife/Resources/Models/` over complex `MeshBuilder.Box()` assemblies for hero buildings, ships, monuments, and props.
- Every Blender script MUST also render a preview PNG (`preview.png`) that the agent visually inspects via `read_file` BEFORE wiring the model into Unity.
- Unity orientation conventions: **Y-up, +Z forward, pivot at ground level (`y = 0`)**, scale `1.0`.
- For visual FX (rain, fire, smoke, magic, fireworks), **NEVER** use opaque `CreatePrimitive` cubes/spheres — ALWAYS use `ParticleSystem` with `MaterialFactory.NewGlow(...)` (`softEdge: true` for fire/smoke, `uvMode: 2` for rain streaks).

## 2. Localization (Ukrainian + Native English)
- Every new UI label, button, tooltip, technology name/description, or notification MUST have a matching native English entry in `Assets/VillageLife/Scripts/Core/Loc.UiCore.cs` (`A(...)` / `R(...)`).
- Never leave untranslated Ukrainian strings that fall back to ugly transliteration (e.g. `"Kyslotnyi"`, `"Zhinky"`).
- Avoid repeating a power's name inside its own `Description(...)` string.

## 3. Performance & Stability
- Never kill, spawn, or notify hundreds of villagers in a single frame — always stagger damage and cap mass kills/spawns to **max 4 per tick** (`TickDisasters71` pattern).
- Never let AI (`Hunt`, `Tame`, `Explore`) target entities across open ocean barriers — always check `CrossesWater71` and cap search radius.
- Always append new values to the **END** of saved enums (`GodPower`, `TechId`, `BuildingType`) to keep existing saves 100% compatible.

## 4. Build, Sync, WebGL & Release Rules
- Always run: `run_prepare.ps1` → `run_selfcheck.ps1` (only run `run_build.ps1` / WebGL build when requested).
- When syncing to `C:\Users\Valik\Desktop\VillageLife_Stage`, ALWAYS preserve `BugReports` (`/XD BugReports`).
- When syncing to `C:\Users\Valik\Desktop\VillageLife_WebGL`, ALWAYS preserve `WebGLFont.ttf` (`/XF WebGLFont.ttf WebGLFont.ttf.meta`).
- **NEVER** run `git push` or create release `.zip` archives without explicit user permission.
- **Mandatory WebGL / itch.io pre-pack checklist:**
  1. **Saves:** verify all saves use `SaveSystem.FlushWebGLPersistence75` (`IDBFS syncfs` + `localStorage` mirror) so saves survive reloads and itch.io build updates.
  2. **Languages & Font:** verify English is the default on first launch (`Loc.cs`), all new strings are translated, and `WebGLFont.ttf` is intact with zero missing glyphs.
  3. **itch.io Launch:** pack WebGL ZIP strictly with POSIX `/` paths (`backslashes=0`), never PowerShell `Compress-Archive`.
