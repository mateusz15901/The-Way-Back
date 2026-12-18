using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using TheWayBack.Chapter01;
using TheWayBack.EditorTools;
using TheWayOut.Blake.Cinematics;
using static TheWayBack.EditorTools.GreyboxKit;
using D = TheWayBack.EditorTools.Chapter01DataBuilder;

namespace TheWayOut.Blake.EditorTools
{
    /// <summary>
    /// Adds red and blue emergency lights that Blake actually sees in scene 03 (coming round at the roadside).
    /// The ambulances' own light bars are too far away and too dim from where he lies, so this adds the spill of a
    /// light bar close by: strobing lights that wash over the road, the kneeling paramedic and the rain, plus a faint
    /// full-screen red/blue wash (<see cref="EmergencyLightWash"/>) so the strobe still reads through blurred,
    /// half-closed eyes. Runs whenever 03_EmergencyRescue is built (registered as a
    /// <c>Chapter01SceneBuilder.SceneAdditions</c> entry), on top of whichever builder made the scene.
    /// </summary>
    [InitializeOnLoad]
    public static class RescueLightsAddition
    {
        /// <summary>Intensity of each light while it is on. The screen wash treats this as full strength.</summary>
        private const float Intensity = 7f;

        static RescueLightsAddition()
        {
            Chapter01SceneBuilder.SceneAdditions.TryGetValue(D.RescueScene, out var existing);
            Chapter01SceneBuilder.SceneAdditions[D.RescueScene] = existing + (System.Action)AddToOpenScene;
        }

        /// <summary>Adds the lights to the open scene. Blake lies at the origin, looking up towards the ambulance (+z).</summary>
        public static void AddToOpenScene()
        {
            var root = new GameObject("--- Emergency Lights (Blake's view) ---").transform;

            // Light bar spill from the nearer ambulance (parked at about z = 14), brought closer than the bar itself
            // so it reaches Blake: lights between him and the vehicle, a pair over the paramedic, and two spots
            // aimed at where he lies so the colours sweep across the frame.
            var bar = Group(root, "Light Bar Spill (flashing)").transform;
            var red = new[]
            {
                PointLight(bar, "Red_Near", new Vector3(-1.4f, 2.4f, 7.5f), new Color(1f, 0.08f, 0.04f), 0f, 16f, LightShadows.None),
                PointLight(bar, "Red_Over Paramedic", new Vector3(1.6f, 2.2f, 2.8f), new Color(1f, 0.08f, 0.04f), 0f, 7f, LightShadows.None),
                SpotLight(bar, "Red_Sweep", new Vector3(-1.8f, 2.6f, 11.5f), Look(new Vector3(-1.8f, 2.6f, 11.5f), new Vector3(0.3f, 0.2f, 1f)),
                    new Color(1f, 0.1f, 0.05f), 0f, 18f, 50f, LightShadows.None)
            };
            var blue = new[]
            {
                PointLight(bar, "Blue_Near", new Vector3(-0.4f, 2.4f, 8f), new Color(0.08f, 0.25f, 1f), 0f, 16f, LightShadows.None),
                PointLight(bar, "Blue_Over Paramedic", new Vector3(-1.2f, 2.2f, 2.4f), new Color(0.08f, 0.25f, 1f), 0f, 7f, LightShadows.None),
                SpotLight(bar, "Blue_Sweep", new Vector3(-1.0f, 2.6f, 11.8f), Look(new Vector3(-1.0f, 2.6f, 11.8f), new Vector3(-0.3f, 0.2f, 1f)),
                    new Color(0.1f, 0.25f, 1f), 0f, 18f, 50f, LightShadows.None)
            };
            var flasher = bar.gameObject.AddComponent<EmergencyLightFlasher>();
            Set(flasher, "redLights", red);
            Set(flasher, "blueLights", blue);
            Set(flasher, "intensity", Intensity);
            Set(flasher, "cycleSeconds", 0.85f);
            Set(flasher, "phaseOffset", 0.37f); // out of step with the ambulance prefabs' own bars

            // The second vehicle further back, slower and dimmer, so the pattern isn't one clean beat.
            var far = Group(root, "Second Vehicle Spill (flashing)").transform;
            var farRed = new[] { PointLight(far, "Red_Far", new Vector3(2.2f, 2.6f, 18f), new Color(1f, 0.08f, 0.04f), 0f, 20f, LightShadows.None) };
            var farBlue = new[] { PointLight(far, "Blue_Far", new Vector3(3.2f, 2.6f, 18.5f), new Color(0.08f, 0.25f, 1f), 0f, 20f, LightShadows.None) };
            var farFlasher = far.gameObject.AddComponent<EmergencyLightFlasher>();
            Set(farFlasher, "redLights", farRed);
            Set(farFlasher, "blueLights", farBlue);
            Set(farFlasher, "intensity", Intensity * 0.6f);
            Set(farFlasher, "cycleSeconds", 1.1f);
            Set(farFlasher, "phaseOffset", 0.8f);

            // Faint screen wash in step with the near lights. Sorts below the Systems UI, so the eyelids,
            // fades and subtitles cover it.
            var canvas = UICanvas(root, "Emergency Light Wash (screen)", 50);
            var image = UIImage(UIStretch(canvas.transform, "Wash"), Color.clear);
            var wash = image.gameObject.AddComponent<EmergencyLightWash>();
            Set(wash, "redLights", red);
            Set(wash, "blueLights", blue);
            Set(wash, "referenceIntensity", Intensity);
            Set(wash, "maxAlpha", 0.1f);
        }

        private static Vector3 Look(Vector3 from, Vector3 to) => Quaternion.LookRotation(to - from).eulerAngles;
    }
}
