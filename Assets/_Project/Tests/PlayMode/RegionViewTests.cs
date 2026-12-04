using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace WonderSound.Tests
{
    public sealed partial class NavigationTests
    {
        [UnityTest]
        public IEnumerator NewRegionMenusKeepLargeTextAndFocusedChoicesVisible()
        {
            yield return Press(UnityEngine.InputSystem.Key.Escape);
            foreach (string id in new[] { "ocean", "castle", "friendship" })
            {
                save.Progress.Region(id).introSeen = true;
                FlowCall("ShowRegion", id, false); yield return null;
                Canvas.ForceUpdateCanvases();
                var labels = root.GetComponentsInChildren<TextMeshProUGUI>();
                Assert.That(labels.Any(label => label.text.StartsWith("›")), Is.True);
                Assert.That(labels.Where(label => label.text.StartsWith("›")).All(label => label.fontSize >= 26), Is.True);
                CaptureRegion(id + "-menu");
                FlowCall("StartRegionLevel", 0, false); yield return Press(UnityEngine.InputSystem.Key.Enter);
                CaptureRegion(id + "-play");
            }
            save.Settings.highContrast = true;
            FlowCall("ShowHome", true); yield return null;
            for (int i = 0; i < 8; i++) yield return Press(UnityEngine.InputSystem.Key.DownArrow);
            Canvas.ForceUpdateCanvases();
            Assert.That(root.GetComponentsInChildren<TextMeshProUGUI>().Count(label => label.text.StartsWith("›")), Is.EqualTo(1));
            CaptureRegion("home-high-contrast-next-page");
        }
        private void CaptureRegion(string name)
        {
            Canvas canvas = root.GetComponentInChildren<Canvas>();
            var cameraObject = new GameObject("Review capture camera");
            Camera camera = cameraObject.AddComponent<Camera>(); camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;
            RenderTexture render = RenderTexture.GetTemporary(1280, 800, 24);
            Texture2D image = new Texture2D(1280, 800, TextureFormat.RGB24, false);
            RenderTexture previous = RenderTexture.active;
            try
            {
                camera.targetTexture = render;
                canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
                Canvas.ForceUpdateCanvases();
                camera.Render(); RenderTexture.active = render;
                image.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); image.Apply();
                string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../TestResults/RegionScreenshots"));
                Directory.CreateDirectory(output); File.WriteAllBytes(Path.Combine(output, name + ".png"), image.EncodeToPNG());
            }
            finally
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.worldCamera = null;
                RenderTexture.active = previous; camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(render);
                UnityEngine.Object.Destroy(image); UnityEngine.Object.Destroy(cameraObject);
            }
        }
    }
}
