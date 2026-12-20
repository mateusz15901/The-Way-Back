using UnityEngine;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Says whether a camera-attached hand animation (watch, book, pickups, tools) is on screen. Jack's body has arms of its own; while
    /// one of these is showing, the body arms are swung out of view (see <c>JackBodyAnimator</c>) so he never has four arms. Callers
    /// just call <see cref="Mark"/> every frame they show arms; nothing needs releasing.
    /// </summary>
    public static class FirstPersonArms
    {
        private static int _lastFrame = -10;

        /// <summary>Call every frame (LateUpdate) while camera-attached arms are visible.</summary>
        public static void Mark() => _lastFrame = Time.frameCount;

        /// <summary>
        /// True while something that must hold the camera still is open (the book): head bob, the limp dip and roll and any other camera motion
        /// stop, so the hands drawn in front of the camera can never slide against it.
        /// </summary>
        public static bool CameraFrozen;

        /// <summary>True if arms were shown this frame or the last.</summary>
        public static bool InUse => Time.frameCount - _lastFrame <= 1;
    }
}
