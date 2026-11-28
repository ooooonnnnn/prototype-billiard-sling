using UnityEngine;

namespace BilliardSling.Tests
{
    /// <summary>Test-only IGrabbable: grabbable on demand, counts the tether callbacks.</summary>
    public class TestGrabbable : MonoBehaviour, IGrabbable
    {
        public bool canBeGrabbed = true;

        public int GrabbedCount { get; private set; }
        public int ReleasedCount { get; private set; }

        public bool CanBeGrabbed => canBeGrabbed;
        public Rigidbody2D Body => GetComponent<Rigidbody2D>();

        public void OnGrabbed() => GrabbedCount++;
        public void OnReleased() => ReleasedCount++;
    }
}
