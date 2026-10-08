# Arcade UI

The UI is authored in prefabs. Runtime controllers populate data, bind actions and animate panels; they do not build screen layouts.

## Editing

- `MenuUI.prefab`: main menu, level list, wardrobe and collection entry points.
- `GameUI.prefab`: HUD, task sidebar, results and continue flow. `SafeArea/LiveStars` holds three task cards; `SafeArea/DebugControls` holds finish/tutorial helpers, visible only in Editor or Development Build.
- `RewardWindow.prefab`: landscape victory panel, star/coin animations, collection preview and rewarded-ad action. `RewardKey.prefab` is the animated key icon. Edit these prefabs directly; ArcadeRewardBuilder only authors the initial assets.
- `ActionButton.prefab`: shared button shape, shadow, label and click sound. Individual instances override colors and labels.
- `LevelCard`, `WardrobeCard`, `CollectionTile`, `TaskRow`: repeated content templates. Edit these assets rather than runtime clones.
- `LevelDetail`, `Collection`, `Continue`: modal layouts and serialized view references.
- `TutorialHint`, `TutorialHighlight`, `TutorialOverlay`: tutorial presentation; assigned to TutorialPlayer in GameScene.

Open a prefab in Prefab Mode to change spacing, colors or typography. Preserve the controller/view reference fields. Apply deliberate scene overrides back to the correct prefab. Menu and GameScene contain prefab instances named Canvas; their ScreenFader references a scene-local fade overlay.

Canvas reference size: 960×720, width/height match 0.5. Product orientation is landscape only. SafeArea handles display cutouts; UIFit scales fixed panel layouts inside the available area. Check 16:9, 16:10 and 4:3 landscape when editing.

## Style

Universal cartoon arcade theme, independent of world scenery:

| Role | Color |
| --- | --- |
| Ink | #101F3D |
| Panel | #213B68 |
| Text | #FFF3D5 |
| Primary action | #FFCA55 |
| Secondary action | #54D6C2 |
| Accent/close | #FF7B77 |

Fredoka One is used for the title; LegacyRuntime supplies Cyrillic interface text. Buttons use a sliced rounded sprite so dimensions remain editable.

## Artwork provenance

`Assets/Art/UI/ArcadeBackdrop.png` was generated with the built-in image generation tool. Art direction: universal cartoon arcade background; deep blue layered rounded ribbons; sparse gold sparkles and coral/teal confetti; uncluttered center; no text, buttons, characters or landscape. This is a summary of the generation brief, not an exact archived prompt.

`Rounded.png` is a procedural white rounded rectangle with transparency, used as a nine-sliced UI sprite.

## Validation and tools

`ClimbUp/UI/Validate prefab references` checks missing scripts and broken serialized references. `ArcadeUIValidation.ValidateMenu()` runs in Play Mode in Menu or the isolated `Assets/Editor/UIReview.unity` scene, checking navigation, level locks, all six wardrobe slots, collection and unchanged coins/outfit. It does not purchase items or complete levels.

`ArcadeUIBuilder` is the initial authoring/migration tool, not a runtime dependency. Do not rebuild to make design changes: Build intentionally refuses to overwrite existing prefab assets. InstallInScenes replaces scene UI and is not an everyday editing command.

UIReview is an editor-only review scene and is not included in the game build. Screenshots under Temp/UIReview are temporary and should not be committed.

Live star states: gold + check means a saved task reward; teal + check means all keys collected this run, with the reward pending a successful finish; an outline shows a pending task; coral + cross means the time target was missed. Saved rewards are never removed on replay. The HUD follows task order and bit identities from LevelConfig, not the number of collected items. `ArcadeUIValidation.ValidateStarStates()` checks these rules and the exact time boundary. The removed upgrade action is no longer connected to MenuUI.

## Tutorial visibility actions

In a TutorialSequence step's Actions list, choose `HideUIAction` or `ShowUIAction` and set the Elements flags. `Gameplay` includes HUD, Stars and Tasks; Hint, Highlights and DebugControls can be selected separately; All includes all six groups. The GameUI prefab's TutorialUIVisibility component owns the scene references, and TutorialPlayer binds its generated hint/highlight instances.

Example: step 1 hides Gameplay, steps 2–4 leave visibility unchanged, step 5 shows Gameplay. Action Exit intentionally does not undo visibility. Repeated Hide is safe; Show restores the original alpha and interaction settings for the selected groups. It does not remove BlockInputAction's independent input block. Finish, stopAfterComplete, disable, destruction and debug restart restore any remaining overrides. A skipped Show step therefore leaves the selection hidden until another Show or tutorial cleanup. Existing sequences are not automatically changed.

## Victory rewards

The reward overlay uses sorting order 200, below the scene fade, and hides gameplay HUD/task/debug groups on victory. The panel fits inside the landscape safe area. Navigation remains available during the animation because LevelManager has already saved earned rewards; only a pending ad temporarily disables navigation.

CollectionRewardView reconstructs the pre-run image from `packCollected - artifactsBanked`, then animates only new banked keys. It never changes saves. CollectionReveal shares the exact cell order/count mapping with the menu collection. Repeat runs do not pretend to unlock duplicate cells; the last key reveals the full image and completion message.

The ×2 button grants one additional `coinsCollected` amount through AdsManager's `win_double_coins` rewarded placement. Zero coins disables the offer. CoinRewardClaim rejects duplicate clicks, repeated/stale callbacks and unsuccessful views; an unsuccessful attempt can be retried. The project currently uses StubAdsService, so production ad SDK integration remains separate. `ClimbUp/UI/Validate reward rules` checks reward idempotency and collection mapping without modifying saves.
