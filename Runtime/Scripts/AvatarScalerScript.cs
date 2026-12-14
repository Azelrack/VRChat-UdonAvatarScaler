using System;
using Azelrack.CommonTools;
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Persistence;
using VRC.SDK3.Rendering;
using VRC.SDKBase;
using VRC.Udon.Common;

namespace Azelrack.AvatarScaler
{
    public class EnumToIntAttribute : PropertyAttribute { }

    public enum ScalingMode
    {
        [Tooltip("Simply applies a ratio compared to base size.")]
        Linear = 0,
        [Tooltip("[Recommended] Applies a power to scaling ratio, to define how the scaling affects growing and shrinking differently.")]
        NonLinear = 1,
        [Tooltip("Lets you define your own curve.")]
        CustomCurve = 2,
    }

    /// <summary>
    /// Controls avatar size, speed and voice range, scaling them appropriately depending on the Avatar Eye Height in use.
    /// </summary>
    /// <remarks>
    /// To use this script, remove from your world object the AvatarScalingSettings and VRCWorldSettings Udon Graph objects, as this one aims to replace them.
    /// See the <see cref="_debugLogs"/> in local game test mode with "Right Shift + ~ + 3" or "Right Maj + ² + 3 on Azerty).
    /// </remarks>
    public class AvatarScalerScript : SizeUdonSharpBehaviour
    {
        #region Constants

        /// <summary>
        /// Key used to persist avatar size in <see cref="PlayerData"/>.
        /// </summary>
        private const string PLAYER_SIZE_KEY = "PlayerSize";

        private const float CAMERA_NEAR_PLANE_SMALL = 0.001f;

        private const float CAMERA_NEAR_PLANE_BIG = 0.05f;

        #endregion

        /// <summary>
        /// Last size coefficient applied to local player.
        /// </summary>
        private float _scaleCoef;

        #region Input fields

        // Controller scaling
        private bool _inputGrabLeft = false;
        private bool _inputUseLeft = false;
        private bool _inputGrabRight = false;
        private bool _inputUseRight = false;
        private float _initialHandDistance = 0f;
        private float _currentHandDistanceDiff = 0f;

        #endregion

        #region Customizable fields

        #region Default movement Speeds

        [Header("--- Default movement speeds ---")] // default is VRChat's defaults.
        [SerializeField] private float _baseStrafeSpeed = 2f;
        [SerializeField] private float _baseJumpImpulse = 2f;
        [SerializeField] private float _baseWalkSpeed = 3f;
        [SerializeField] private float _baseRunSpeed = 4f;
        [SerializeField] private float _baseGravityStrength = 1f;

        #endregion

        #region Audio Range

        [Header("--- Audio Range ---")]
        [SerializeField]
        [Tooltip("Distance in meters player voice will start to fall off.")]
        private float _baseVoiceDistanceNear = 0f;

        [SerializeField]
        [Tooltip("Distance in meters player voice can be heard. VRChat default is 25, I recommend 150 for size worlds, " +
            "if you want to be able to hear small people on the ground.")]
        private float _baseVoiceDistanceFar = 150f;

        [SerializeField]
        [Tooltip("Area width of the player voice emitter. 0 = just a point on space, 1 = 1m width. " +
            "Useful to make very big player's voices origin cover more space.")]
        private float _baseVoiceVolumetricRadius = 0.1f;

        [SerializeField]
        [Tooltip("Maximum audio multiplier when growing. Prevents players from having crazy voice range when very big. " +
            "Default will limit increase to 3 times the far/near values for any scaling mode. Input 1 to effectively remove audio scaling for big players.")]
        private float _maxAudioMultiplier = 3f;

        [SerializeField]
        [Tooltip("When shrinking, player voice and avatar audio will shrink too, forcing bigger people to get their head close to hear them. " +
            "Can feel somewhat realistic, but really do not recommend for hangout worlds.")]
        private bool _shrinkingAffectsAudioRange = false;

        #endregion

        #region Scaling mode

        [Header("--- Scaling mode ---")]
        [SerializeField, EnumToInt, Tooltip("Choose how much size affects character features")]
        private int _scalingMode = 1;

        /// <summary>
        /// Used by <see cref="ScalingMode.NonLinear"/> to reduce the impact of shrinking.
        /// Default is 0.5f, reducing the slowdown when shrinking.
        /// </summary>
        [SerializeField]
        [Tooltip("Controls how size impacts shrinking, reducing the number below 1.0 means losing less speed and other aspects.")]
        private float _nonLinearDownscaleExponent = 0.5f;

        /// <summary>
        /// Used by <see cref="ScalingMode.NonLinear"/> to reduce the impact of growing.
        /// Default is 0.8f, reduces speeds a bit when growing, avoiding the player to be too fast (personal preference).
        /// </summary>
        [SerializeField]
        [Tooltip("Controls how size impacts growth, reducing the number below 1.0 means gaining less speed and other aspects.")]
        private float _nonLinearUpscaleExponent = 0.9f;

        /// <summary>
        /// Uses unity <see cref="AnimationCurve"/> to allow world creator to define a custom scaling curve using GUI.
        /// </summary>
        [SerializeField]
        [Tooltip("Custom is used to influence the ratio PlayerHeight/ReferenceSize, not directly the height!")]
        private AnimationCurve _customScalingCurve =
            new AnimationCurve(new Keyframe(0, 0.25f), new Keyframe(1f, 1f), new Keyframe(100f, 80f));

        #endregion

        #region Scaling keys and speed

        [Header("--- Scaling keys and speed ---")]
        [SerializeField]
        [Tooltip("Desktop players can keep this key pressed to shrink.")]
        private KeyCode _keyboardShrinkKey = KeyCode.K;

        [SerializeField]
        [Tooltip("Desktop players can keep this key pressed to grow.")]
        private KeyCode _keyboardGrowKey = KeyCode.L;

        [SerializeField]
        [Tooltip("Defines the speed at which players will get resized, when using resize keys/controls. Value will be added/removed from size every frame.")]
        private float _playerScalingSpeedKeyboard = 1.5f;

        [SerializeField]
        [Tooltip("Defines the speed at which players will get resized, when using resize keys/controls. Value will be added/removed from size every frame.")]
        private float _playerScalingSpeedVR = 1.5f;

        #endregion

        #region Size limits & rules

        [Header("--- Size limits & rules ---")]
        [SerializeField]
        [Tooltip("Prevents player to get out of 'Min Height' and 'Max Height' bounds.")]
        private bool _enforceLimits = false;

        [SerializeField]
        [Tooltip("Allows players to use VRChat's size radial menu in Action menu. Please note this menu is limited by VRChat from 0.2m to 5m.")]
        private bool _allowSizeMenu = true;

        [SerializeField]
        [Tooltip("Enables the size gesture and keys, allowing players to go from MinHeight to MaxHeight without being limited by VRChat's size menu.")]
        private bool _allowSizeGestureAndKeys = true;

        [SerializeField]
        [Tooltip("Keeping jump linear ensures avatar to better jump across obstacles like furniture.")]
        private bool _jumpStaysLinear = true;

        [SerializeField]
        [Tooltip("Maximum allowed height. Even if VRChat scale menu only goes to 5, SDK limits to 100 in editor, but ingame it can go up to 10 000.")]
        [Range(0.1f, 10000f)]
        private float _maxHeight = 1000f; // Players using scalers can bypass this limit, but Udon won't let us.

        [SerializeField]
        [Tooltip("Minimum allowed height. VRChat height menu can go as down as 0.1. Camera near plane will be adjusted automatically.")]
        [Range(0.1f, 100f)]
        private float _minHeight = 0.1f;

        #endregion

        #region Extra

        [Header("--- Extra ---")]

        [SerializeField]
        [Tooltip("When players get smaller than 0.4m, their camera near plane will get adjusted to avoid their own body to clip in their camera. " +
            "Side effect to this option is that small players may see the distant environment disappearing, and may encounter some issues with distant light sources.")]
        private bool _autoAdjustCameraNearClipPlane = true;

        [SerializeField]
        [Tooltip("Use VRChat persistence to save last user size, and restore it when they log in.")]
        private bool _usePersistenceForSize = false;

        #endregion

        #endregion

        #region Public properties

        public float ReferenceSize => _referenceSize;

        #endregion

        #region Private properties

        private bool IsScalingGestureActive =>
            _inputUseLeft && _inputUseRight && _inputGrabLeft && _inputGrabRight;

        #endregion

        #region Unity Messages

        private void Start()
        {
            // Failsafe until I do a custom editor.
            if (_maxHeight < _minHeight)
            {
                var temp = _maxHeight;
                _maxHeight = _minHeight;
                _minHeight = temp;
                Debug.LogWarning("Your max height was inferior to min height, values have been swapped.");
            }
        }

        private void Update()
        {
            if (!_allowSizeGestureAndKeys)
                return;

            // Keyboard size controls (can be kept pressed).
            if (Input.GetKey(_keyboardShrinkKey))
                AddToSize(Networking.LocalPlayer, -_playerScalingSpeedKeyboard * Time.deltaTime, true);
            else if (Input.GetKey(_keyboardGrowKey))
                AddToSize(Networking.LocalPlayer, _playerScalingSpeedKeyboard * Time.deltaTime, true);
            else // VR Controller size controls
                ProcessVRScalingInput(Networking.LocalPlayer);

            // Desktop scaling persistence
            if (Input.GetKeyUp(_keyboardGrowKey) || Input.GetKeyUp(_keyboardShrinkKey))
                TrySaveSizeToPersistence();
        }

        /// <summary>
        /// When player uses the rescaling gesture, this processes the scaling direction and speed.
        /// </summary>
        private void ProcessVRScalingInput(VRCPlayerApi playerApi)
        {
            if (IsScalingGestureActive)
            {
                var sizeRatio = GetSizeRatio(playerApi);
                var leftHandPos = playerApi.GetBonePosition(HumanBodyBones.LeftHand);
                var rightHandPos = playerApi.GetBonePosition(HumanBodyBones.RightHand);
                var currentHandDistance = Vector3.Distance(leftHandPos, rightHandPos) / sizeRatio;

                if (_initialHandDistance == 0)
                    _initialHandDistance = currentHandDistance;
                else
                    _currentHandDistanceDiff = Math.Abs(_initialHandDistance - currentHandDistance);

                // Ensure we don't start scaling with controller noisy movements,
                // Player has to move their hand 5cm before gesture counts.
                if (_currentHandDistanceDiff > 0.05f)
                {
                    var increaseSpeed = _playerScalingSpeedVR * Time.deltaTime * sizeRatio;
                    AddToSize(playerApi, _initialHandDistance > currentHandDistance ? -increaseSpeed : increaseSpeed);
                }
            }
            else if (_initialHandDistance != 0)
            {
                _initialHandDistance = 0f;
                _currentHandDistanceDiff = 0f;
                TrySaveSizeToPersistence();
            }
        }

        private void TrySaveSizeToPersistence()
        {
            // Save the height when player stops scaling to avoid flooding persistence queue.
            if (_usePersistenceForSize)
            {
                PlayerData.SetFloat(PLAYER_SIZE_KEY, Networking.LocalPlayer.GetAvatarEyeHeightAsMeters());
                TryPublishDebug($"Persisted height: {Networking.LocalPlayer.GetAvatarEyeHeightAsMeters()}");
            }
        }

        #endregion

        #region UdonSharpBehaviour events

        /// <summary>
        /// Restores previous player size, if <see cref="_usePersistence"/> is enabled.
        /// They are high chances the player avatar is not loaded yet at this moment, and the restore will silently fail.
        /// </summary>
        public override void OnPlayerRestored(VRCPlayerApi player) => RestorePlayerHeight(player);

        /// <summary>
        /// Applying the restore on avatar change to avoid the player loading during <see cref="OnPlayerRestored(VRCPlayerApi)"/>.
        /// It's also nice for them to see their current size being persisted despite the avatar change.
        /// </summary>
        public override void OnAvatarChanged(VRCPlayerApi player) => RestorePlayerHeight(player);

        /// <summary>
        /// Restore the currently saved player size.
        /// TODO: restore the previous height when changing avatar, even if persistence is disabled.
        /// </summary>
        private void RestorePlayerHeight(VRCPlayerApi player)
        {
            if (!Utilities.IsValid(player) || !player.isLocal)
                return;

            // Restore Size
            if (_usePersistenceForSize && PlayerData.TryGetFloat(player, PLAYER_SIZE_KEY, out float previousSize) && previousSize > 0)
            {
                player.SetAvatarEyeHeightByMeters(previousSize);
                TryPublishDebug($"Scaler restored player size: {previousSize}");
            }
            else // Force application of current size to ensure proper scaling on join.
                player.SetAvatarEyeHeightByMeters(player.GetAvatarEyeHeightAsMeters());
        }

        public override void OnPlayerJoined(VRCPlayerApi player)
        {
            // Height management methods only works for local player, each client manages its own size.
            if (!player.isLocal)
                return;

            if (_enforceLimits)
            {
                player.SetAvatarEyeHeightMaximumByMeters(_maxHeight);
                player.SetAvatarEyeHeightMinimumByMeters(_minHeight);
            }

            player.SetManualAvatarScalingAllowed(_allowSizeMenu);

            TryWriteExtraLog(player,
                $"VRChat size menu is " + (_allowSizeMenu ? "allowed" : "unallowed") +
                $"Size gesture use is " + (_allowSizeGestureAndKeys ? "allowed" : "unallowed") +
                $" Max height: {_maxHeight}m, Min height: {_minHeight}m");

            // Apply sound scaling to players already present in instance
            foreach (VRCPlayerApi otherPlayer in VRCPlayerApi.GetPlayers())
            {
                ApplyAudioScaleChange(
                    otherPlayer,
                    GetSizeRatio(otherPlayer.GetAvatarEyeHeightAsMeters()
                ));
            }
        }

        public override void OnAvatarEyeHeightChanged(VRCPlayerApi player, float prevEyeHeightAsMeters)
        {
            if (!player.isLocal)
            {
                var distantPlayerHeight = player.GetAvatarEyeHeightAsMeters();
                ApplyScaling(player, distantPlayerHeight);
                return;
            }

            float currentHeight = player.GetAvatarEyeHeightAsMeters();

            if (_enforceLimits)
            {
                float clampedHeight = Mathf.Clamp(currentHeight, _minHeight, _maxHeight);
                bool outOfBounds = Mathf.Abs(clampedHeight - currentHeight) > float.Epsilon;

                // If we detect a mismatch in height bigger than float value margin error, enforce height.
                if (outOfBounds)
                {
                    TryWriteExtraLog(player, $"went from {prevEyeHeightAsMeters}m to {currentHeight}m. Enforcing height limit to {clampedHeight}m");
                    player.SetAvatarEyeHeightByMeters(clampedHeight);
                    currentHeight = clampedHeight;
                }
            }

            // Adjust camera near clip plane to avoid clipping issues when very small.
            if (_autoAdjustCameraNearClipPlane)
            {
                if (currentHeight < 0.4f && VRCCameraSettings.ScreenCamera.NearClipPlane != CAMERA_NEAR_PLANE_SMALL)
                    VRCCameraSettings.ScreenCamera.NearClipPlane = CAMERA_NEAR_PLANE_SMALL;
                else if (currentHeight > 0.4f && VRCCameraSettings.ScreenCamera.NearClipPlane != CAMERA_NEAR_PLANE_BIG)
                    VRCCameraSettings.ScreenCamera.NearClipPlane = CAMERA_NEAR_PLANE_BIG;
            }

            ApplyScaling(player, currentHeight);
        }

        public override void InputUse(bool value, UdonInputEventArgs args)
        {
            if (args.handType == HandType.LEFT)
                _inputUseLeft = args.boolValue;
            if (args.handType == HandType.RIGHT)
                _inputUseRight = args.boolValue;
        }

        public override void InputGrab(bool value, UdonInputEventArgs args)
        {
            if (args.handType == HandType.LEFT)
                _inputGrabLeft = args.boolValue;
            if (args.handType == HandType.RIGHT)
                _inputGrabRight = args.boolValue;
        }

        #endregion

        #region Scaling methods
        //--- Some of these methods are public to allow potential use in your scripts.

        /// <summary>
        /// Get player size ratio compared to <see cref="_referenceSize"/>.
        /// </summary>
        public float GetSizeRatio(VRCPlayerApi player) => GetSizeRatio(player.GetAvatarEyeHeightAsMeters());

        /// <summary>
        /// Will create the scaling coeficient matching the <see cref="ScalingMode"/> in use.
        /// </summary>
        /// <param name="ratio">Current size divided by <see cref="_referenceSize"/></param>.
        public float GetScaleCoef(float ratio)
        {
            // Using assemblies with U# forces to use int instead of enum in serialized fields.
            switch (_scalingMode)
            {
                // NonLinear
                case 1:
                    float power = ratio < 1f ? _nonLinearDownscaleExponent : _nonLinearUpscaleExponent;
                    return Mathf.Pow(ratio, power);
                // CustomCurve
                case 2:
                    return _customScalingCurve.Evaluate(ratio);
                // Linear
                case 0:
                default:
                    return ratio;
            }
        }

        /// <summary>
        /// Scale avatar features depending on <see cref="_scalingMode"/> and <see cref="VRCPlayerApi.GetAvatarEyeHeightAsMeters"/>.
        /// </summary>
        private void ApplyScaling(VRCPlayerApi player, float currentSize)
        {
            float ratio = GetSizeRatio(currentSize);
            _scaleCoef = GetScaleCoef(ratio);

            if (_debugLogs)
                TryWriteExtraLog(player, $"Size coef is: {_scaleCoef}");

            if (player.isLocal)
            {
                // Movement scaling
                player.SetStrafeSpeed(_baseStrafeSpeed * _scaleCoef);
                player.SetWalkSpeed(_baseWalkSpeed * _scaleCoef);
                player.SetRunSpeed(_baseRunSpeed * _scaleCoef);

                if (_jumpStaysLinear)
                {
                    player.SetGravityStrength(_baseGravityStrength * ratio);
                    player.SetJumpImpulse(_baseJumpImpulse * ratio);
                }
                else
                {
                    player.SetGravityStrength(_baseGravityStrength * _scaleCoef);
                    player.SetJumpImpulse(_baseJumpImpulse * _scaleCoef);
                }
            }

            ApplyAudioScaleChange(player, _scaleCoef);
        }

        /// <summary>
        /// Applies a scale ratio to any existing <see cref="VRCPlayerApi.playerId"/>.
        /// </summary>
        public void ApplyAudioScaleChange(VRCPlayerApi playerToEdit, float ratio)
        {
            // Limits audio scaling to avoid crazy ranges on big players.
            ratio = Mathf.Min(ratio, _maxAudioMultiplier);

            // Voice and audio scaling needs to be linear, otherwise it could affect too much player's ability to be heard.
            // Near
            playerToEdit.SetVoiceDistanceNear(ApplyAudioScaling(_baseVoiceDistanceNear, ratio));

            // Far
            float audioFar = ApplyAudioScaling(_baseVoiceDistanceFar, ratio);
            playerToEdit.SetVoiceDistanceFar(audioFar);
            playerToEdit.SetAvatarAudioFarRadius(audioFar);

            // Volumetric Radius (always scales)
            float audioVolumetricRadius = _baseVoiceVolumetricRadius * ratio;
            playerToEdit.SetVoiceVolumetricRadius(audioVolumetricRadius);
            playerToEdit.SetAvatarAudioVolumetricRadius(audioVolumetricRadius);

            if (_debugLogs)
            {
                TryWriteExtraLog(playerToEdit,
                    $"Applied audio scaling.\n" +
                    $"Voice Near: {playerToEdit.GetVoiceDistanceNear()}m, " +
                    $"Voice Far: {playerToEdit.GetVoiceDistanceFar()}m, " +
                    $"Voice Volumetric Radius: {playerToEdit.GetVoiceVolumetricRadius()}m"
                );
            }
        }

        /// <summary>
        /// Adapts audio ranges to <paramref name="ratio"/>, but does not reduces shrunk people voice radius,
        /// as it would make them almost impossible to hear.
        /// </summary>
        private float ApplyAudioScaling(float baseDistance, float ratio)
        {
            if (_shrinkingAffectsAudioRange || ratio > 1)
                return baseDistance * ratio;
            return baseDistance;
        }

        /// <summary>
        /// Simply add an increment to player's current size.
        /// </summary>
        /// <param name="localPlayer">Local player.</param>
        /// <param name="increment">Value to add to current size.</param>
        /// <param name="ratioIncrement">Apply the current size ratio to increment or not.</param>
        public void AddToSize(VRCPlayerApi localPlayer, float increment, bool ratioIncrement = false)
        {
            var currentSize = localPlayer.GetAvatarEyeHeightAsMeters();
            if (ratioIncrement)
                increment *= GetSizeRatio(currentSize);
            var newHeight = currentSize + increment;
            if (_enforceLimits)
                newHeight = Mathf.Clamp(newHeight, _minHeight, _maxHeight);
            localPlayer.SetAvatarEyeHeightByMeters(newHeight);
        }

        #endregion

        #region Toggle Methods

        /// <summary>
        /// Directly called by external UI to toggle the size gesture on.
        /// </summary>
        public void _ToggleScalingGestureOn() => SetLocalPlayerScalingGesture(true);

        /// <summary>
        /// Directly called by external UI to toggle the size gesture off.
        /// </summary>
        public void _ToggleScalingGestureOff() => SetLocalPlayerScalingGesture(false);

        /// <summary>
        /// Chose to toggle the size gesture on/off.
        /// </summary>
        public void SetLocalPlayerScalingGesture(bool toggle) => _allowSizeGestureAndKeys = toggle;

        #endregion

        #region Logging

        private void TryWriteExtraLog(VRCPlayerApi player, string message)
        {
            if (_debugLogs)
                Debug.Log($"[{nameof(AvatarScalerScript)}] Player #{player.playerId} '{player.displayName}': {message}");
        }

        #endregion
    }
}