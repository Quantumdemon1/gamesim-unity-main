using System;
using System.Reflection;
using Gamesim.Presentation;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Gamesim.Tests.EditMode
{
    public sealed class GrownPieceOwnershipTests
    {
        // Edit mode calls no OnDestroy on a component without [ExecuteAlways], so the holder's own
        // clean-up runs by hand before it goes, as the studio's shutdown tests do.
        private static void CleanUp(GrownPiece piece)
        {
            var method = typeof(GrownPiece).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic,
                null, Type.EmptyTypes, null);
            Assert.That(method, Is.Not.Null, "The holder's zero-argument OnDestroy exists.");
            method.Invoke(piece, null);
        }

        [Test]
        public void SharedMeshSurvivesRemovingTheHolder()
        {
            var parent = new GameObject("Head");
            var mesh = new Mesh { vertices = new[] { Vector3.zero, Vector3.right, Vector3.up } };
            try
            {
                var piece = GrownPiece.AttachShared(parent.transform, "frames", "test-frames", mesh, Array.Empty<Material>());
                Assert.That(piece.ItemId, Is.EqualTo("test-frames"));
                Assert.That(piece.Mesh, Is.SameAs(mesh));
                Assert.That(piece.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(mesh));
                CleanUp(piece);
                GrownPiece.RemoveAll(parent, "frames");
                Assert.That(piece == null, Is.True);
                Assert.That(mesh != null, Is.True, "The attached asset must survive its wearer.");
                Assert.That(mesh.vertexCount, Is.EqualTo(3));
            }
            finally
            {
                Object.DestroyImmediate(parent);
                if (mesh != null) Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void MissingParentOrMeshCreatesNoHolder()
        {
            var head = new GameObject("Head");
            var mesh = new Mesh();
            try
            {
                Assert.That(GrownPiece.AttachShared(null, "frames", "test", mesh, null), Is.Null);
                Assert.That(GrownPiece.AttachShared(head.transform, "frames", "test", null, null), Is.Null);
                Assert.That(head.transform.childCount, Is.Zero);
            }
            finally
            {
                Object.DestroyImmediate(head);
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void BuiltMeshIsDestroyedWithItsHolder()
        {
            var head = new GameObject("Head");
            Mesh generated = null;
            try
            {
                // Exercise the actual internal Attach path with a one-triangle head-space mesh.
                // Its head frame and mesh builder are private to the presentation assembly.
                var attach = typeof(GrownPiece).GetMethod("Attach", BindingFlags.NonPublic | BindingFlags.Static);
                var parameters = attach.GetParameters();
                var frameType = parameters[0].ParameterType;
                var frame = Activator.CreateInstance(frameType);
                frameType.GetField("Right").SetValue(frame, Vector3.right);
                frameType.GetField("Up").SetValue(frame, Vector3.up);
                frameType.GetField("Forward").SetValue(frame, Vector3.forward);
                var partsType = parameters[4].ParameterType;
                var parts = Activator.CreateInstance(partsType);
                var vertex = partsType.GetMethod("Vertex");
                foreach (var point in new[] { Vector3.zero, Vector3.right, Vector3.up })
                    vertex.Invoke(parts, new object[] { point, Vector3.forward, new Vector2(point.x, point.y) });
                partsType.GetMethod("Triangle").Invoke(parts, new object[] { 0, 0, 1, 2 });
                var piece = (GrownPiece)attach.Invoke(null, new object[] { frame, head.transform, "built", "test", parts, new Material[1] });
                generated = piece.Mesh;
                Assert.That(generated.vertexCount, Is.EqualTo(3));
                Assert.That(piece.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(generated));
                CleanUp(piece);
                Object.DestroyImmediate(piece.gameObject);
                Assert.That(generated == null, Is.True, "The piece owns the mesh it built.");
            }
            finally
            {
                Object.DestroyImmediate(head);
                if (generated != null) Object.DestroyImmediate(generated);
            }
        }
    }
}
