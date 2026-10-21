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
        public void JamDetection_TriggersRescueAndAllowsUndo()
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

            StepSimulationUntil(() => _session.IsWaitingUndoRescue.Value && _session.CanUndo());

            Assert.IsTrue(_session.IsWaitingUndoRescue.Value);
            Assert.IsTrue(_session.CanUndo());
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
