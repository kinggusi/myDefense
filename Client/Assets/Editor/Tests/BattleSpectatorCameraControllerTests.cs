using System.Reflection;
using MyDefense.Battle.Presentation;
using MyDefense.Shared.Contracts;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MyDefense.Battle.Tests
{
    public sealed class BattleSpectatorCameraControllerTests
    {
        private const string BattleScenePath = "Assets/Scenes/Battle.unity";

        [TestCase(MatchState.RUNNING, PlayerBattleState.ELIMINATED, PlayerBattleState.ACTIVE, true, false, true)]
        [TestCase(MatchState.RUNNING, PlayerBattleState.SPECTATING, PlayerBattleState.ACTIVE, true, false, true)]
        [TestCase(MatchState.RUNNING, PlayerBattleState.ACTIVE, PlayerBattleState.ACTIVE, true, false, false)]
        [TestCase(MatchState.RUNNING, PlayerBattleState.ELIMINATED, PlayerBattleState.ELIMINATED, true, false, false)]
        [TestCase(MatchState.RUNNING, PlayerBattleState.ELIMINATED, PlayerBattleState.ACTIVE, false, false, false)]
        [TestCase(MatchState.RUNNING, PlayerBattleState.ELIMINATED, PlayerBattleState.ACTIVE, true, true, false)]
        [TestCase(MatchState.FAILED, PlayerBattleState.ELIMINATED, PlayerBattleState.ACTIVE, true, false, false)]
        [TestCase(MatchState.CLEARED, PlayerBattleState.SPECTATING, PlayerBattleState.ACTIVE, true, false, false)]
        public void ObservingRequiresASurvivingCoopPartner(MatchState match, PlayerBattleState local,
            PlayerBattleState partner, bool registered, bool isDaily, bool expected)
        {
            Assert.That(BattleSpectatorCameraController.CanWatchPartner(match, local, partner, registered, isDaily),
                Is.EqualTo(expected));
        }

        [Test]
        public void ControllerExposesSpectatorStateAndTargetSlot()
        {
            Assert.That(typeof(BattleSpectatorCameraController).GetProperty(nameof(BattleSpectatorCameraController.IsSpectating)), Is.Not.Null);
            Assert.That(typeof(BattleSpectatorCameraController).GetProperty(nameof(BattleSpectatorCameraController.SpectatorTargetSlot)), Is.Not.Null);
            Assert.That(typeof(BattleSpectatorCameraController).GetMethod("EnterSpectatorMode", BindingFlags.Instance | BindingFlags.NonPublic), Is.Not.Null);
            Assert.That(typeof(BattleSpectatorCameraController).GetMethod("RestoreNormalCamera", BindingFlags.Instance | BindingFlags.NonPublic), Is.Not.Null);
        }

        [TestCase(390, 844)]
        [TestCase(844, 390)]
        public void SpectatorFramesThePresentedFieldAndRestoresTheLastGameplayPose(int width, int height)
        {
            Scene scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var view = new GameObject("Spectator", typeof(Camera));
                SceneManager.MoveGameObjectToScene(view, scene);
                Camera camera = view.GetComponent<Camera>();
                camera.orthographic = true;
                camera.aspect = (float)width / height;
                var spectator = view.AddComponent<BattleSpectatorCameraController>();
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(BattleSpectatorCameraController).GetField("_camera", flags).SetValue(spectator, camera);
                var grid = new GameObject("Presented survivor grid");
                SceneManager.MoveGameObjectToScene(grid, scene);
                grid.transform.position = new Vector3(1f, 0f, 6f);
                grid.transform.rotation = Quaternion.Euler(0, 180, 0);
                for (int x = 0; x < 6; x++) for (int z = 0; z < 4; z++)
                {
                    var tile = new GameObject($"Tile_{x}_{z}");
                    tile.transform.SetParent(grid.transform, false);
                    tile.transform.localPosition = new Vector3(x - 2.5f, 0, z - 1.5f);
                }
                Vector3 gameplayPosition = new Vector3(0, 15, -3);
                Quaternion gameplayRotation = Quaternion.Euler(80, 0, 0);
                camera.transform.SetPositionAndRotation(gameplayPosition, gameplayRotation);
                camera.orthographicSize = 13;
                Rect world = BattleHudLayout.Calculate(width, height, new Rect(9, 14, width - 18, height - 30)).World;
                typeof(BattleSpectatorCameraController).GetMethod("EnterSpectatorMode", flags)
                    .Invoke(spectator, new object[] { grid.transform, 2 });
                MethodInfo step = typeof(BattleSpectatorCameraController).GetMethod("FrameSpectator", flags);
                Assert.That(step, Is.Not.Null, "The spectator transition must continue on later frames.");
                step.Invoke(spectator, new object[] { .05f, world, width, height });
                Vector3 firstFrame = camera.transform.position;
                step.Invoke(spectator, new object[] { .5f, world, width, height });
                Assert.That(Vector3.Distance(firstFrame, camera.transform.position), Is.GreaterThan(.05f));
                Assert.That(camera.orthographicSize, Is.LessThan(13));
                Assert.That(Quaternion.Angle(camera.transform.rotation, gameplayRotation), Is.LessThan(.01f));
                foreach (Transform tile in grid.transform)
                {
                    Vector3 p = camera.WorldToViewportPoint(tile.position);
                    Assert.That(world.Contains(new Vector2(p.x * width, p.y * height)), Is.True, tile.name);
                }
                Vector3 field = camera.WorldToViewportPoint(grid.transform.position);
                Assert.That(Mathf.Abs(field.x * width - world.center.x), Is.LessThan(2));
                Assert.That(Mathf.Abs(field.y * height - world.center.y), Is.LessThan(world.height * .05f));
                Rect shiftedWorld = new Rect(world.x, world.y + world.height * .12f, world.width, world.height * .80f);
                step.Invoke(spectator, new object[] { .02f, shiftedWorld, width, height });
                field = camera.WorldToViewportPoint(grid.transform.position);
                Assert.That(Mathf.Abs(field.y * height - shiftedWorld.center.y), Is.LessThan(shiftedWorld.height * .05f));
                typeof(BattleSpectatorCameraController).GetMethod("RestoreNormalCamera", flags).Invoke(spectator, null);
                Assert.That(camera.transform.position, Is.EqualTo(gameplayPosition));
                Assert.That(Quaternion.Angle(camera.transform.rotation, gameplayRotation), Is.LessThan(.01f));
                Assert.That(camera.orthographicSize, Is.EqualTo(13));

                // HUD ownership can end before observation, for instance when a scene UI is disabled.
                var framing = view.AddComponent<BattleFieldFraming>();
                Vector3 authoredPosition = new Vector3(2, 23, -7);
                const float authoredSize = 19;
                foreach (var pair in new (string name, object value)[] {
                    ("_camera", camera), ("_spectator", spectator), ("_originalPosition", authoredPosition),
                    ("_originalSize", authoredSize), ("_framed", true) })
                    typeof(BattleFieldFraming).GetField(pair.name, flags).SetValue(framing, pair.value);
                typeof(BattleSpectatorCameraController).GetMethod("EnterSpectatorMode", flags)
                    .Invoke(spectator, new object[] { grid.transform, 2 });
                step.Invoke(spectator, new object[] { .6f, world, width, height });
                Vector3 observedPosition = camera.transform.position;
                typeof(BattleFieldFraming).GetMethod("Restore", flags).Invoke(framing, null);
                Assert.That(camera.transform.position, Is.EqualTo(observedPosition));
                typeof(BattleSpectatorCameraController).GetMethod("RestoreNormalCamera", flags).Invoke(spectator, null);
                Assert.That(camera.transform.position, Is.EqualTo(authoredPosition));
                Assert.That(camera.orthographicSize, Is.EqualTo(authoredSize));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void BattleSceneMainCameraHasSpectatorController()
        {
            Scene scene = EditorSceneManager.GetSceneByPath(BattleScenePath);
            bool openedByTest = false;
            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(BattleScenePath, OpenSceneMode.Additive);
                openedByTest = true;
            }

            try
            {
                GameObject cameraObject = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    if (root.name == "Main Camera")
                    {
                        cameraObject = root;
                        break;
                    }
                }
                Assert.That(cameraObject, Is.Not.Null);
                Camera camera = cameraObject.GetComponent<Camera>();
                BattleSpectatorCameraController controller = cameraObject.GetComponent<BattleSpectatorCameraController>();
                if (camera == null || controller == null)
                    Assert.Fail("Main Camera is missing the required camera/spectator components.");
            }
            finally
            {
                if (openedByTest)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
