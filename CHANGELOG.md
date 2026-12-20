# Changelog

## 1.0.7 - Minor update, to do if you update my common tools package
### Change
- Improved tooltips.
- Updated naming conventions in CommonTools.
- Replaced the limit management silly float epsilon precision with a decimal value.
- Using ScalingMode enum in GetScaleCoef instead of the int values for clarity.

## 1.0.6 - Important persistence and growth fixes, new options, minor performance improvements
### New
- Reference Size has a public property in case world creator wants to use it as a reference outside of script.
- Github actions automated release pipeline.
### Change
- **Growing speed stays consistent whatever player's framerate is.**
- Default config no longer enforces limits or persists Player's size.
- Persist size only when scaling stops for performance.
- Auto Adjust Near Clip Plane is now an opt-out option in the extra category.
- Using SizeUdonSharpBehavior as base class.
### Fix
- **Player persisted size not always applied on join because of racing conditions of Avatar loading after OnPlayerRestored being called.**
- Custom curve default config was not trying to scale ratio but height.

## 1.0.5 - UI Update and Udon logic improvements
### New
- Two new public methods, _ToggleScalingGestureOn and _ToggleScalingGestureOff you can use to manage gesture toggle with external UI.
### Change
- Scaler now makes a proper use of OnAvatarEyeHeightChanged event, and no longer uses network calls.
- Size gesture toggle uses the SimpleToggle prefab from my minimal UI package "Udon Common Tools", used by my different systems.
- Toggle persistence is now managed externally by SimpleToggle script (you can disable persistence in "Size Gesture Toggle" object in hierarchy).

## 1.0.4 - Toggle Setting & Persistence fix
### Fix
- Scaling gesture toggle could change following another player's settings.

## 1.0.3 - Size Gesture improved
### New
- Reference Size used to be a constant, and is now customizable from the editor (it's the value we consider as the default/base for all scaling features and calculations).
- Scaling doesn't start immediately when triggering the gesture, player now has to move controllers in one direction for aproximaltely 5 real life centimeters (limits accidental gestures, and feels much better when doing it intentionally).
- When using persistence, if the size gesture bool is modified outside of the scaler script, it will detect it and use the new setting (handy if you use external UI prefabs).
### Change
- Changed Max Height to 10 000 as it's the new maximum since OSC Avatar Scaling update.
- Improved some tooltip descs.
## Fix
- Late joiners would not locally apply the sound scaling to players already present in instance.

## 1.0.2 - Hotfix for ScaleDebugScript
- Exception caused by a renamed method in AvatarScalerScript.cs that was not renamed in ScaleDebugScript.cs.

## 1.0.1 - Gravity & sound improvements
### Change
- Jump stays by default linear whatever scaling mode is in use, to ensure player stays able to move properly through obstacles like furniture.
- Removed confusing "Speed Boost", as it was only somewhat useful for debug.
- Reference Size is now 1.7m instead of 1.8m, since average avatar size on VRC is pretty low.
- Always scale audio/voice volumetrics with avatar.
- Renamed "Shrinking Affects Audio" in "Shrinking Affects Audio Range" as volumetrics are no longer concerned. (breaks previously set option value)

## 1.0.0 - Audio fix and first stable version !
### New
- Customizable hard limit for audio scaling, to avoid big players to get crazy voice ranges.
### Change
- Updated audio default values to improve hearing of very small player to very big ones.
### Fix
- Audio scaling is now properly streamed to all clients and applied to all players, but only every 0.5sec to avoid network events overload.


## 0.1.1 - VPM fix
### Change
- Editor PropertyDrawer to convert enum in int, as using assembly prevents U## to serialize enum types.
### Fix
- Created assembly for package installation to work properly.


## 0.1 - Scaling basics and debug.
### New
- Ingame rescale using VR controllers or keyboard, with customizable keys for keyboard.
- UI toggle prefab to activate or deactivate rescaling.
- Changing size adapts avatar speed, gravity, jump height, voice range and audio range.
- Chose between linear, non linear and custom curve how scale affects avatar speed and range.
- Option in prefab settings to persist user size and gesture toggle.
- Debug UI prefab to display how local player size is affected by the scaler.
- Camera near plane is automatically adjusted when players shrinks below 0.4m.
### Note
Audio scaling is not fully working yet.