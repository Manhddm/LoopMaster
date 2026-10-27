using LoopMaster.Development.Scripts.Game.Session;
using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Splines;
using Unity.Mathematics;
using LoopMaster.Core.Actor.Box;
using LoopMaster.Core.Actor.Cube;
using LoopMaster.Core.Actor.Path;
using LoopMaster.Core.Data;
using LoopMaster.Core.Domain;
using LoopMaster.Development.Scripts.Game;
using LoopMaster.Development.Scripts.Game.Boxs;
using LoopMaster.Development.Scripts.Game.Cubes;
using LoopMaster.Development.Scripts.Game.Factory.Cube;
using LoopMaster.Development.Scripts.Game.Factory.Slice;
using LoopMaster.Development.Scripts.Game.Map;

namespace LoopMaster.Tests.Editor
{
    [TestFixture]
    public class PuzzleSessionTests
    {
        private List<GameObject> _trackedObjects;
        private FakeCubeFactory _cubeFactory;
        private FakeSliceFactory _sliceFactory;
        private PuzzleSession _session;

        [SetUp]
        public void SetUp()
        {
            _trackedObjects = new List<GameObject>();
            _cubeFactory = new FakeCubeFactory(_trackedObjects);
            _sliceFactory = new FakeSliceFactory(_trackedObjects);
            _session = new PuzzleSession(_cubeFactory, _sliceFactory);
        }

        [TearDown]
        public void TearDown()
        {
            if (_session != null)
            {
                _session.Clear();
            }

            for (int i = 0; i < _trackedObjects.Count; i++)
            {
                if (_trackedObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_trackedObjects[i]);
                }
            }
            _trackedObjects.Clear();
        }

        private static Spline CreateClosedSpline()
        {
            var knots = new BezierKnot[]
            {
                new BezierKnot(new float3(0, 0, 0)),
                new BezierKnot(new float3(10, 0, 0)),
                new BezierKnot(new float3(10, 0, 10)),
                new BezierKnot(new float3(0, 0, 10))
            };
            return new Spline(knots, closed: true);
        }

        private Box CreateBox(int id, BoxType type, int[] cubeTypes)
        {
            var go = new GameObject($"Box_{id}");
            _trackedObjects.Add(go);
            var box = go.AddComponent<Box>();
            for (int i = 0; i < cubeTypes.Length; i++)
            {
                var cubeGo = new GameObject($"Cube_{id}_{i}");
                _trackedObjects.Add(cubeGo);
                var cube = cubeGo.AddComponent<Cube>();
                cube.Initialize(cubeTypes[i]);
                box.Cubes.Add(cube);
            }
            return box;
        }

        private static LevelGameData CreateLevel(int pathCapacityInSlots, params (BoxType type, int[] cubes, int isEnterOnly)[] configs)
        {
            var level = new LevelGameData
            {
                PathLength = pathCapacityInSlots,
                Boxes = new List<BoxData>()
            };
            foreach (var cfg in configs)
            {
                var bData = new BoxData
                {
                    BoxType = cfg.type,
                    IsEnterOnly = cfg.isEnterOnly,
                    Cubes = new List<CubeData>()
                };
                foreach (var t in cfg.cubes)
                {
                    bData.Cubes.Add(new CubeData { Type = t });
                }
                level.Boxes.Add(bData);
            }
            return level;
        }

        private void StepSimulationUntil(Func<bool> condition, float maxSimulatedSeconds = 30f)
        {
            float elapsed = 0f;
            const float dt = 0.05f;
            while (!condition() && elapsed < maxSimulatedSeconds)
            {
                _session.Tick(dt);
                _session.ValidateInvariants();
                elapsed += dt;
            }
            Assert.IsTrue(condition(), $"Simulation reached timeout ({maxSimulatedSeconds}s) without satisfying condition.");
        }

        [Test]
        public void SendAndReceive_SlicesTravelAndArriveAtMatchingBox()
        {
            var spline = CreateClosedSpline();
            var path = new PathRuntime(spline);
            var paths = new[] { path };

            var box0 = CreateBox(0, BoxType.Normal, new[] { 1 });
            var box1 = CreateBox(1, BoxType.Normal, Array.Empty<int>());
            var boxes = new[] { box0, box1 };

            var routes = new[]
            {
                new BoxRoute(0, 0f),
                new BoxRoute(0, 10f)
            };

            var level = CreateLevel(5,
                (BoxType.Normal, new[] { 1 }, 0),
                (BoxType.Normal, Array.Empty<int>(), 0)
            );

            _session.Initialize(level, paths, routes, boxes);
            Assert.AreEqual(PuzzleState.Playing, _session.State.CurrentValue);
            _session.ValidateInvariants();

            var result = _session.TrySend(0);
            Assert.AreEqual(MoveResult.Accepted, result);

            StepSimulationUntil(() => box1.Count == 1 && box1.StoredSlices == 10 && _session.RoadOccupied.Value == 0);

            Assert.AreEqual(0, box0.Count);
            Assert.AreEqual(1, box1.Count);
            Assert.AreEqual(1, box1.TopCube.ColorId);
            Assert.AreEqual(10, box1.TopCube.SliceCount);
            Assert.AreEqual(0, _session.RoadOccupied.Value);
            Assert.AreEqual(0, _session.RoadReserved);
            _session.ValidateInvariants();
        }

        [Test]
        public void EmissionOrder_PreservedBetweenSequentialSendCalls()
        {
            var spline = CreateClosedSpline();
            var path = new PathRuntime(spline);
            var paths = new[] { path };

            var box0 = CreateBox(0, BoxType.Normal, new[] { 1 });
            var box1 = CreateBox(1, BoxType.Normal, new[] { 2 });
            var box2 = CreateBox(2, BoxType.Normal, Array.Empty<int>());
            var boxes = new[] { box0, box1, box2 };

            var routes = new[]
            {
                new BoxRoute(0, 0f),
                new BoxRoute(0, 2f),
                new BoxRoute(0, 15f)
            };

            var level = CreateLevel(10,
                (BoxType.Normal, new[] { 1 }, 0),
                (BoxType.Normal, new[] { 2 }, 0),
                (BoxType.Normal, Array.Empty<int>(), 0)
            );

            _session.Initialize(level, paths, routes, boxes);
            _session.ValidateInvariants();

            Assert.AreEqual(MoveResult.Accepted, _session.TrySend(0));
            Assert.AreEqual(MoveResult.Accepted, _session.TrySend(1));

            Assert.AreEqual(box0, _session.GetLane(path).EmittingBox);
            Assert.Greater(box1.EmissionOrder, box0.EmissionOrder);

            StepSimulationUntil(() => box0.PendingEmission == 0 && !box0.IsEmitting);

            StepSimulationUntil(() => box1.PendingEmission == 0 && !box1.IsEmitting);

            _session.ValidateInvariants();
        }

        [Test]
        public void BoxCompletion_FiresWhenBoxBecomesFullSingleColor_AndWinsWhenAllUnitsDone()
        {
            var spline = CreateClosedSpline();
            var path = new PathRuntime(spline);
            var paths = new[] { path };

            var box0 = CreateBox(0, BoxType.Normal, new[] { 1 });
            var box1 = CreateBox(1, BoxType.Normal, new[] { 1, 1, 1 });
            var boxes = new[] { box0, box1 };

            var routes = new[]
            {
                new BoxRoute(0, 0f),
                new BoxRoute(0, 10f)
            };

            var level = CreateLevel(5,
                (BoxType.Normal, new[] { 1 }, 0),
                (BoxType.Normal, new[] { 1, 1, 1 }, 0)
            );

            _session.Initialize(level, paths, routes, boxes);
            _session.ValidateInvariants();

            Assert.AreEqual(MoveResult.Accepted, _session.TrySend(0));

            StepSimulationUntil(() => _session.State.CurrentValue == PuzzleState.Won);

            Assert.AreEqual(1, _session.CompletedBoxes);
            Assert.AreEqual(40, _session.CompletedUnits);
            Assert.AreEqual(_session.TotalUnits, _session.CompletedUnits);
            _session.ValidateInvariants();
        }

        [Test]
        public void JamDetection_SlowsDownThenFailsWithoutUndoWindow()
        {
            var spline = CreateClosedSpline();
            var path = new PathRuntime(spline);
            var paths = new[] { path };

            var box0 = CreateBox(0, BoxType.Normal, new[] { 2, 1 });
            var box1 = CreateBox(1, BoxType.Normal, new[] { 2, 2, 2, 2 });
            var boxes = new[] { box0, box1 };

            var routes = new[]
            {
                new BoxRoute(0, 0f),
                new BoxRoute(0, 10f)
            };

            var level = CreateLevel(1,
                (BoxType.Normal, new[] { 2, 1 }, 0),
                (BoxType.Normal, new[] { 2, 2, 2, 2 }, 1)
            );

            _session.Initialize(level, paths, routes, boxes);
            _session.ValidateInvariants();

            Assert.AreEqual(MoveResult.Accepted, _session.TrySend(0));

            // Kẹt cứng: bắt đầu pha chậm dần. State vẫn Playing nhưng mọi thao tác bị chặn,
            // không còn cửa sổ 5 s để bấm Undo.
            StepSimulationUntil(() => _session.IsLosing.CurrentValue);

            Assert.AreEqual(PuzzleState.Playing, _session.State.CurrentValue);
            Assert.IsFalse(_session.CanUndo());
            Assert.AreEqual(MoveResult.NotPlaying, _session.TrySend(0));
            _session.ValidateInvariants();

            // Chậm dần rồi dừng hẳn -> chốt thua.
            StepSimulationUntil(() => _session.State.CurrentValue == PuzzleState.Failed);
            Assert.IsFalse(_session.IsLosing.CurrentValue);
            _session.ValidateInvariants();
        }

        [Test]
        public void Emission_RejectsCubeWhenRemainingRoadCapacityCannotHoldIt()
        {
            // Capacity 10 slice; box0 nhả 2 slice (cube trên cùng chỉ có 2 slice) -> còn trống 8.
            // box1 có cube 10 slice nên KHÔNG được nhả nửa vời: không nhả slice nào.
            var path = new PathRuntime(CreateClosedSpline());
            var paths = new[] { path };

            var box0 = CreateBox(0, BoxType.Normal, new[] { 2, 1 });
            box0.Cubes[1].SetSliceCount(2);
            var box1 = CreateBox(1, BoxType.Normal, new[] { 1 });
            var boxes = new[] { box0, box1 };

            var routes = new[] { new BoxRoute(0, 0f), new BoxRoute(0, 10f) };
            var level = CreateLevel(1,
                (BoxType.Normal, new[] { 2, 1 }, 0),
                (BoxType.Normal, new[] { 1 }, 0)
            );

            _session.Initialize(level, paths, routes, boxes);
            _session.ValidateInvariants();

            Assert.AreEqual(MoveResult.Accepted, _session.TrySend(0));
            StepSimulationUntil(() => _session.RoadOccupied.Value == 2);

            Assert.AreEqual(8, _session.RoadAvailable);
            Assert.AreEqual(MoveResult.PathFull, _session.TrySend(1));

            // Bị từ chối thì không được đổi bất kỳ con số nào.
            Assert.AreEqual(0, box1.PendingEmission);
            Assert.AreEqual(0, _session.RoadReserved);
            Assert.AreEqual(1, box1.Count);
            Assert.AreEqual(10, box1.Cubes[0].SliceCount);
            _session.ValidateInvariants();
        }

        [Test]
        public void Emission_AcceptsCubeThatFitsExactlyInRemainingRoadCapacity()
        {
            // Cùng tình huống trên nhưng cube của box1 chỉ có 8 slice -> vừa khít chỗ trống nên được nhả.
            var path = new PathRuntime(CreateClosedSpline());
            var paths = new[] { path };

            var box0 = CreateBox(0, BoxType.Normal, new[] { 2, 1 });
            box0.Cubes[1].SetSliceCount(2);
            var box1 = CreateBox(1, BoxType.Normal, new[] { 1 });
            box1.Cubes[0].SetSliceCount(8);
            var boxes = new[] { box0, box1 };

            var routes = new[] { new BoxRoute(0, 0f), new BoxRoute(0, 10f) };
            var level = CreateLevel(1,
                (BoxType.Normal, new[] { 2, 1 }, 0),
                (BoxType.Normal, new[] { 1 }, 0)
            );

            _session.Initialize(level, paths, routes, boxes);
            _session.ValidateInvariants();

            Assert.AreEqual(MoveResult.Accepted, _session.TrySend(0));
            StepSimulationUntil(() => _session.RoadOccupied.Value == 2);

            Assert.AreEqual(8, _session.RoadAvailable);
            Assert.AreEqual(MoveResult.Accepted, _session.TrySend(1));
            Assert.AreEqual(8, box1.PendingEmission);
            Assert.AreEqual(8, _session.RoadReserved);
            _session.ValidateInvariants();
        }

        [Test]
        public void BoxNumLock_BlocksReceivingUntilCountReachesZero()
        {
            var path = new PathRuntime(CreateClosedSpline());
            var box = CreateBox(0, BoxType.Normal, new[] { 1 });
            var data = new BoxData
            {
                BoxType = BoxType.Normal,
                NumLock = 2,
                Cubes = new List<CubeData> { new CubeData { Type = 1 } }
            };

            box.Initialize(0, data, path, 0f, false);

            Assert.AreEqual(2, box.NumLock);
            Assert.IsTrue(box.IsNumLocked);
            Assert.IsFalse(box.CanReceive);
            Assert.IsFalse(box.CanReceiveColor(1));
            // Number lock là luật đã hỗ trợ: không được đẩy level vào trạng thái unsupported.
            Assert.IsFalse(box.HasUnsupportedRules);

            Assert.IsFalse(box.ConsumeNumLock());
            Assert.AreEqual(1, box.NumLock);
            Assert.IsFalse(box.CanReceive);

            Assert.IsTrue(box.ConsumeNumLock());
            Assert.AreEqual(0, box.NumLock);
            Assert.IsFalse(box.IsNumLocked);
            Assert.IsTrue(box.CanReceive);
            Assert.IsTrue(box.CanReceiveColor(1));
        }

        [Test]
        public void BoxNumLock_DecrementsOnAnyBoxCompletion()
        {
            var path = new PathRuntime(CreateClosedSpline());
            var paths = new[] { path };

            var box0 = CreateBox(0, BoxType.Normal, new[] { 1 });
            var box1 = CreateBox(1, BoxType.Normal, new[] { 1, 1, 1 });
            var box2 = CreateBox(2, BoxType.Normal, new[] { 2 });
            var boxes = new[] { box0, box1, box2 };
            var routes = new[]
            {
                new BoxRoute(0, 0f),
                new BoxRoute(0, 10f),
                new BoxRoute(0, 20f)
            };
            var level = CreateLevel(5,
                (BoxType.Normal, new[] { 1 }, 0),
                (BoxType.Normal, new[] { 1, 1, 1 }, 0),
                (BoxType.Normal, new[] { 2 }, 0)
            );
            level.Boxes[2].NumLock = 2;

            _session.Initialize(level, paths, routes, boxes);
            _session.ValidateInvariants();
            Assert.AreEqual(2, box2.NumLock);
            Assert.IsFalse(box2.CanReceive);
            Assert.IsFalse(_session.HasUnsupportedRules);

            Assert.AreEqual(MoveResult.Accepted, _session.TrySend(0));
            StepSimulationUntil(() => _session.CompletedBoxes == 1);

            // Mọi khay số giảm 1 khi bất kỳ khay màu nào hoàn thành, kể cả khay đang bị băng.
            Assert.AreEqual(1, box2.NumLock);
            Assert.IsFalse(box2.CanReceive);
            Assert.AreEqual(PuzzleState.Playing, _session.State.CurrentValue);
            _session.ValidateInvariants();
        }

        [Test]
        public void Slots_CountWholeCubesRoundedUp()
        {
            // 35/70 slice = 3.5 cube -> UI phải hiện 4/7.
            Assert.AreEqual(0, PuzzleSession.SlicesToSlots(0));
            Assert.AreEqual(1, PuzzleSession.SlicesToSlots(1));
            Assert.AreEqual(1, PuzzleSession.SlicesToSlots(10));
            Assert.AreEqual(2, PuzzleSession.SlicesToSlots(11));
            Assert.AreEqual(4, PuzzleSession.SlicesToSlots(35));
            Assert.AreEqual(7, PuzzleSession.SlicesToSlots(70));

            var path = new PathRuntime(CreateClosedSpline());
            var paths = new[] { path };

            var box0 = CreateBox(0, BoxType.Normal, new[] { 2, 1 });
            var boxes = new[] { box0 };
            var routes = new[] { new BoxRoute(0, 0f) };
            var level = CreateLevel(2, (BoxType.Normal, new[] { 2, 1 }, 0));

            _session.Initialize(level, paths, routes, boxes);
            Assert.AreEqual(2, _session.SlotCapacity);
            Assert.AreEqual(0, _session.SlotOccupied.Value);

            Assert.AreEqual(MoveResult.Accepted, _session.TrySend(0));
            StepSimulationUntil(() => _session.RoadOccupied.Value == 10);

            // 10/20 slice = một cube nguyên vẹn -> 1 ô (không phải 0.5).
            Assert.AreEqual(1, _session.SlotOccupied.Value);

            _session.Clear();
            Assert.AreEqual(0, _session.SlotOccupied.Value);
        }

        [Test]
        public void Revive_AfterFailure_ReturnsToPlayingAndAddsCapacity()
        {
            var spline = CreateClosedSpline();
            var path = new PathRuntime(spline);
            var paths = new[] { path };

            var box0 = CreateBox(0, BoxType.Normal, new[] { 2, 1 });
            var box1 = CreateBox(1, BoxType.Normal, new[] { 2, 2, 2, 2 });
            var boxes = new[] { box0, box1 };

            var routes = new[]
            {
                new BoxRoute(0, 0f),
                new BoxRoute(0, 10f)
            };

            var level = CreateLevel(1,
                (BoxType.Normal, new[] { 2, 1 }, 0),
                (BoxType.Normal, new[] { 2, 2, 2, 2 }, 1)
            );

            _session.Initialize(level, paths, routes, boxes);
            _session.ValidateInvariants();

            Assert.AreEqual(MoveResult.Accepted, _session.TrySend(0));
            StepSimulationUntil(() => _session.State.CurrentValue == PuzzleState.Failed);

            // Sau khi thua thì mọi thao tác gửi phải bị chặn.
            Assert.AreEqual(MoveResult.NotPlaying, _session.TrySend(0));

            int capacityBefore = _session.RoadCapacity;
            Assert.IsTrue(_session.TryRevive(2));

            // Hồi sinh phải mở khóa phiên (nếu không Tick/TrySend vẫn đứng im) và cộng thêm 2 ô.
            Assert.AreEqual(PuzzleState.Playing, _session.State.CurrentValue);
            Assert.AreEqual(capacityBefore + 2 * 10, _session.RoadCapacity);
            Assert.AreEqual(3, _session.SlotCapacity);
            Assert.IsFalse(_session.IsLosing.CurrentValue);
            _session.ValidateInvariants();
        }

        [Test]
        public void SliceFeel_AppliesSquashStretchScaleAndComboEvents()
        {
            Assert.AreEqual(0.4f, PuzzleSession.SliceJumpTime, 0.0001f);
            Assert.AreEqual(0.4f, PuzzleSession.EmissionDuration, 0.0001f);
            Assert.AreEqual(0.4f, PuzzleSession.ReceiveDuration, 0.0001f);
            Assert.AreEqual(0.05f, PuzzleSession.NormalSliceInterval, 0.0001f);
            Assert.AreEqual(0.032f, PuzzleSession.SpeedUpSliceInterval, 0.0001f);
            Assert.AreEqual(0.3f, PuzzleSession.PostReleaseDelay, 0.0001f);
            Assert.AreEqual(2.2f, Slice.DefaultJumpPower, 0.0001f);

            var path = new PathRuntime(CreateClosedSpline());
            var paths = new[] { path };
            var box0 = CreateBox(0, BoxType.Normal, new[] { 1 });
            var box1 = CreateBox(1, BoxType.Normal, Array.Empty<int>());
            var boxes = new[] { box0, box1 };
            var routes = new[] { new BoxRoute(0, 0f), new BoxRoute(0, 10f) };
            var level = CreateLevel(5,
                (BoxType.Normal, new[] { 1 }, 0),
                (BoxType.Normal, Array.Empty<int>(), 0)
            );

            int emittedCount = 0;
            var receivingCombos = new List<int>();
            _session.SliceEmitted += () => emittedCount++;
            _session.SliceReceiving += combo => receivingCombos.Add(combo);

            _session.Initialize(level, paths, routes, boxes);
            Assert.AreEqual(MoveResult.Accepted, _session.TrySend(0));

            StepSimulationUntil(() => _session.RoadOccupied.Value == 10);
            Assert.AreEqual(10, emittedCount);
            Assert.AreEqual(Slice.DefaultTransferBeltScale, _session.Slices[0].CachedTransform.localScale);

            StepSimulationUntil(() => box1.StoredSlices == 10);
            Assert.AreEqual(10, receivingCombos.Count);
            for (int i = 0; i < 10; i++)
                Assert.AreEqual(i, receivingCombos[i]);
            _session.ValidateInvariants();
        }

        private class FakeCubeFactory : ICubeFactory
        {
            private readonly List<GameObject> _tracked;
            public FakeCubeFactory(List<GameObject> tracked) => _tracked = tracked;

            public Cube Create(CubeData data)
            {
                var go = new GameObject("FakeCube");
                _tracked.Add(go);
                var cube = go.AddComponent<Cube>();
                cube.Initialize(data);
                return cube;
            }

            public Cube Create(int type, MapBuilder layout = null)
            {
                var go = new GameObject("FakeCube");
                _tracked.Add(go);
                var cube = go.AddComponent<Cube>();
                cube.Initialize(type, layout);
                return cube;
            }

            public void Prewarm(int count) { }
        }

        private class FakeSliceFactory : ISliceFactory
        {
            private readonly List<GameObject> _tracked;
            public FakeSliceFactory(List<GameObject> tracked) => _tracked = tracked;

            public Slice Create(int type)
            {
                var go = new GameObject("FakeSlice");
                _tracked.Add(go);
                var slice = go.AddComponent<Slice>();
                return slice;
            }

            public void Configure(Slice slice, int type) { }
            public void Prewarm(int count) { }
        }
    }
}
