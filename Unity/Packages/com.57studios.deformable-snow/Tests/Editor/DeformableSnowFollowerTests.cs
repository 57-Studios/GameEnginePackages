using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Studios57.DeformableSnow.Editor.Tests
{
    public sealed class DeformableSnowFollowerTests
    {
        private GameObject wrapper;
        private DeformableSnowFollower follower;

        [SetUp]
        public void SetUp()
        {
            wrapper = new GameObject("Character wrapper");
            follower = wrapper.AddComponent<DeformableSnowFollower>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(wrapper);

        [Test]
        public void FollowTargetUsesTheMovingChildControllerOnAWrapper()
        {
            var player = AddChild("Player");
            player.gameObject.AddComponent<CharacterController>();

            Assert.AreSame(player, follower.ResolveFollowTarget());
            player.position = new Vector3(24f, 0f, 16f);
            Assert.AreEqual(player.position, follower.ResolveFollowTarget().position);
            Assert.AreEqual(Vector3.zero, wrapper.transform.position);
        }

        [Test]
        public void FollowTargetPrefersTheControllerOnTheFollowerObject()
        {
            wrapper.AddComponent<CharacterController>();
            AddChild("Nested controller").gameObject.AddComponent<CharacterController>();

            Assert.AreSame(wrapper.transform, follower.ResolveFollowTarget());
        }

        [Test]
        public void FollowTargetSupportsManualSelectionWhenTheWrapperHasMultipleControllers()
        {
            AddChild("First controller").gameObject.AddComponent<CharacterController>();
            var second = AddChild("Second controller");
            second.gameObject.AddComponent<CharacterController>();
            Assert.AreSame(wrapper.transform, follower.ResolveFollowTarget());

            using var serializedFollower = new SerializedObject(follower);
            serializedFollower.FindProperty("followTarget").objectReferenceValue = second;
            serializedFollower.ApplyModifiedPropertiesWithoutUndo();

            Assert.AreSame(second, follower.ResolveFollowTarget());
        }

        private Transform AddChild(string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(wrapper.transform, false);
            return child;
        }
    }
}
