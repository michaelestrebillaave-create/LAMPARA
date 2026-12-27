# LAMPARA™: Ang Pagbabalik ni Simoun

**An Augmented Reality–Based Interactive Narrative Adventure Featuring Simoun in El Filibusterismo**

LAMPARA is an educational Android game based on José Rizal's *El Filibusterismo*. You
play as Simoun, the disguised jeweler, through conversations, choices and artifacts
found in augmented reality. It is a capstone project of STI College – General Santos,
Bachelor of Science in Information Technology.

This repository holds C# source code, 3D models, interface art, sound and music from the game.

## The game

- **Story:** 7 Main Quests and 20 Sub Quests, plus a prologue and a Tutorial
- **Choices and Suspicion:** wrong answers raise Suspicion, and at 100 Simoun's cover is blown
- **AR artifact hunt:** search your room, find the artifact and examine it for clues
- **Book of Knowledge:** the novel's characters and artifacts in 3D
- **Languages:** English, Filipino and Spanish

## Built with

Unity 6 (URP) · C# · AR Foundation · ARCore · Node.js · Express · MySQL

## Developers

- Michael M. Estrebilla · Lead Game Developer
- Alexis M. Dela Peña · Lead Web and Backend Developer
- Charmy King N. Sotaridona · Lead Asset Manager

## Code guide

| Folder | What to look at |
|---|---|
| `Scripts/FX` | Game feel: sounds made in code, screen shake, particles, loading screen |
| `Scripts/UI` | Shared UI rules, run-time skins, tap areas, live text translation |
| `Scripts/Dialogue` | The dialogue camera and how characters idle, talk and look at the speaker |
| `Scripts/Quests` | Cutscene player, AR briefing, door transition, replay picker, scenery merging |
| `Scripts/Glossary` | The Book of Knowledge: page turning, model loading and the 3D viewer |
| `Scripts/Achievements` | The trophy cabinet screen and its pop-ups |
| `Scripts/Lobby` | Leaderboard board, Quest Map, mail and first-time guides |
| `Scripts/Intro` | The splash sequence and the prologue with its subtitles |
| `Scripts/Tutorial` | The coach tips |
| `Scripts/Currency` | The jeweler's shop screen |
| `Scripts/Settings` | Graphics levels by device, heat guard, options screen |
| `Scripts/EntranceHarbor`, `Scripts/Environment` | Low-poly water, flags, smoke and light |
| `Scripts/AR` | AR support check, notice cards, image tracking, hunt display and dust effect |
| `Scripts/Auth`, `Core`, `Player`, `SceneFlow` | Sign-in page visuals and small helpers |
| `Scripts/Editor` | Unity editor tools that build maps, render portraits and check data |

## Assets

| Folder | What to look at |
|---|---|
| `Assets/Models` | Artifact models with their textures |
| `Assets/UI` | Interface art: brass buttons, medals, seals and icons |
| `Assets/SFX` | Interface sounds and cutscene Foley |
| `Assets/VFX` | The tutorial spotlight shader |
| `Assets/BGM` | An excerpt of the cutscene theme |

## Copyright

© 2026 Michael M. Estrebilla, Alexis M. Dela Peña and Charmy King N. Sotaridona.
All rights reserved. For viewing only; see [LICENSE](LICENSE).
