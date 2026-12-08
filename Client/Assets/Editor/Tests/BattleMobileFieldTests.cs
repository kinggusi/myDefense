using MyDefense.Battle.Presentation;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MyDefenseGame.Editor.Tests
{
    public sealed class BattleMobileFieldTests
    {
        [TestCase(390,844,0,45,390,765,90)]
        [TestCase(320,640,0,0,320,640,60)]
        [TestCase(844,390,47,21,750,369,60)]
        public void EntireFieldProjectsBetweenControlsOnFirstAndSubsequentFit(
            int width, int height, int x, int y, int safeWidth, int safeHeight, float pitch)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var go = new GameObject("Field camera", typeof(Camera));
                SceneManager.MoveGameObjectToScene(go, scene);
                Camera camera = go.GetComponent<Camera>();
                camera.orthographic = true;
                camera.aspect = (float)width / height;
                camera.transform.SetPositionAndRotation(new Vector3(3, 20, -10), Quaternion.Euler(pitch, 0, 0));
                Bounds bounds = new Bounds(new Vector3(2, .85f, -1), new Vector3(9, 1.7f, 14));
                var usable = BattleHudLayout.Calculate(width, height, new Rect(x,y,safeWidth,safeHeight)).World;
                BattleFieldFraming.Fit(camera, bounds, usable, width, height);
                Vector3 firstPosition = camera.transform.position;
                float firstSize = camera.orthographicSize;
                foreach (int dx in new[] {-1, 1})
                foreach (int dy in new[] {-1, 1})
                foreach (int dz in new[] {-1, 1})
                {
                    Vector3 position = bounds.center + Vector3.Scale(bounds.extents, new Vector3(dx,dy,dz));
                    Vector3 screen = camera.WorldToViewportPoint(position);
                    Assert.That(screen.z, Is.GreaterThan(0));
                    Assert.That(screen.x * width, Is.InRange(usable.xMin - .01f, usable.xMax + .01f));
                    Assert.That(screen.y * height, Is.InRange(usable.yMin - .01f, usable.yMax + .01f));
                }
                BattleFieldFraming.Fit(camera, bounds, usable, width, height);
                Assert.That(Vector3.Distance(firstPosition, camera.transform.position), Is.LessThan(.0001f));
                Assert.That(camera.orthographicSize, Is.EqualTo(firstSize));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase("BattleLoop", true)]
        [TestCase("Kidnap", false)]
        [TestCase("Merge", false)]
        [TestCase("Mutation", false)]
        [TestCase("Wave", false)]
        public void RuntimeAudioBankShipsLoopAndIndividualShortEffects(string name, bool loop)
        {
            AudioClip clip = Resources.Load<AudioClip>("Battle/Presentation/Audio/" + name);
            Assert.That(clip, Is.Not.Null, name);
            Assert.That(clip.channels, Is.EqualTo(loop ? 2 : 1));
            Assert.That(clip.length, Is.InRange(loop ? 31.9f : .2f, loop ? 32.1f : 3f));
            Assert.That(clip.loadType, Is.EqualTo(loop ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad));
        }
    }
}
