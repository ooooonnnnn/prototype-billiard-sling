// Assets/Scripts/Combat/IGrabbable.cs
using UnityEngine;
namespace BilliardSling
{
    public interface IGrabbable
    {
        bool CanBeGrabbed { get; }   // base enemy: always true
        Rigidbody2D Body { get; }
        void OnGrabbed();            // tether attached; enemy must stop its own AI movement
        void OnReleased();           // tether detached/thrown
    }
}
