// Assets/Scripts/Combat/IGrabbable.cs
using UnityEngine;
namespace BilliardSling
{
    public interface IGrabbable
    {
        bool CanBeGrabbed { get; }   // base enemy: true only while knocked out (incl. dead)
        Rigidbody2D Body { get; }
        void OnGrabbed();            // tether attached; enemy must stop its own AI movement
        void OnReleased();           // tether detached/thrown
    }
}
