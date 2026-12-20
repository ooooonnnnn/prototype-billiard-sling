using System.Collections.Generic;
using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Glue (see <see cref="GluePuddle"/>): sticky enemies and stuck groups.
    ///
    /// - Every glued enemy belongs to a <see cref="GlueGroup"/>. A puddle gives an enemy that is alone
    ///   a group of 1 with capacity n; a group of k enemies that touches a puddle gets capacity n + k.
    ///   Stick points left = capacity - size (never below 0). Stickiness belongs to the whole group.
    /// - While a group has at least 1 point left, any contact between one of its members and another
    ///   enemy (walking or flying, alone or in a group) merges the two, even beyond the capacity; the
    ///   merged group keeps the larger capacity. A group with no points left stays together but no
    ///   longer sticks. Walls never stick.
    /// - A sticky enemy alone (group of 1) behaves like any other enemy. Two or more are a rigid group:
    ///   one compound Rigidbody2D (object "GlueGroup", mass = member count) carries a copy of each
    ///   member's collider (<see cref="BodySlingGroupCollider"/>) at the member's offset; the members'
    ///   own bodies are switched off and their transforms follow. So the engine resolves every contact
    ///   against the whole group's mass. Inert: no walking; the body's linear damping (copied from the
    ///   members' Rigidbody2D) slows it like any enemy, so a push or a hit carries over. It flies while it
    ///   is faster than the stop speed, then rests (no steering) and drifts to a stop.
    /// - A stick replaces the impact (no damage); the merged group goes on with the momentum of both
    ///   parts (total momentum / total mass), and one Bounced event is raised if either part was flying.
    /// - The player's body hitting a member bursts the group: the compound body is removed and every member
    ///   is launched straight away from the group's centre at the group's burst speed; the member that
    ///   was hit also takes the body hit's damage. A sticky enemy alone just loses its stickiness and
    ///   is launched as usual.
    /// - A member killed in flight stays in the group until it stops, then is removed as usual.
    /// - Tint: a glued enemy's sprite takes the puddle's colour while its group has stick points left,
    ///   a fainter version (halfway to its own colour) with none left, and its own colour again once it
    ///   is out of any group. The dead colour wins over both.
    /// </summary>
    public partial class BodySlingEnemy
    {
        private static readonly List<GlueGroup> groups = new List<GlueGroup>();
        private static readonly List<GlueGroup> groupsToStep = new List<GlueGroup>();

        /// <summary>Colour of the puddle's prefab, for <see cref="Glue(int, float)"/>.</summary>
        public static readonly Color DefaultGlueColor = new Color(0.91f, 0.85f, 0.54f, 1f);

        /// <summary>Tint of a group with no stick points left: this far from the enemy's colour to the glue colour.</summary>
        private const float FullGroupTint = 0.5f;

        private GlueGroup group;
        private BodySlingGroupCollider groupCollider; // set while in a rigid group
        private Color untintedColor;
        private bool untintedColorKnown;

        /// <summary>The glue group of this enemy, or null if it was never glued (or its group burst).</summary>
        public GlueGroup Group => group;

        /// <summary>Sticky enemy, or member of a group with stick points left.</summary>
        public bool IsSticky => group != null && group.IsSticky;

        private bool InRigidGroup => group != null && group.IsRigid;

        /// <summary>Mass of the body, or of the whole rigid group it belongs to.</summary>
        public float Mass => InRigidGroup ? group.Mass : body.mass;

        private static void ResetGlueStatics()
        {
            groups.Clear();
            groupsToStep.Clear();
        }

        /// <summary>Glues with the default glue colour.</summary>
        public void Glue(int stickCount, float burstSpeed) => Glue(stickCount, burstSpeed, DefaultGlueColor);

        /// <summary>Called by a glue puddle this enemy touches.</summary>
        public void Glue(int stickCount, float burstSpeed, Color glueColor)
        {
            if (group == null)
            {
                group = new GlueGroup();
                group.members.Add(this);
                groups.Add(group);
                group.Capacity = stickCount;
            }
            else
                group.Capacity = stickCount + group.Count;
            group.BurstSpeed = burstSpeed;
            group.GlueColor = glueColor;
            group.RefreshTints();
        }

        /// <summary>Glue colour (faint without stick points), own colour outside a group; dead colour wins.</summary>
        private void RefreshTint()
        {
            if (spriteRenderer == null)
                return;
            if (health.IsDead)
            {
                spriteRenderer.color = deadColor;
                return;
            }
            if (!untintedColorKnown)
            {
                untintedColor = spriteRenderer.color;
                untintedColorKnown = true;
            }
            spriteRenderer.color = group == null ? untintedColor
                : group.IsSticky ? group.GlueColor
                : Color.Lerp(untintedColor, group.GlueColor, FullGroupTint);
        }

        /// <summary>Once per physics step, before the engine moves the bodies.</summary>
        private static void StepGlue(float dt)
        {
            groupsToStep.Clear();
            groupsToStep.AddRange(groups);
            foreach (GlueGroup g in groupsToStep)
                if (g.IsRigid && groups.Contains(g))
                    g.Step(dt);
            GluePuddle.CheckAll(active);
        }

        /// <summary>Leaves the group (death or removal); a group left with one enemy lets it go on alone.</summary>
        private void LeaveGroup()
        {
            if (group == null)
                return;
            GlueGroup g = group;
            g.Leave(this); // needs the group to find this enemy's position
            group = null;
            RefreshTint();
            g.RefreshTints();
        }

        /// <summary>Body hit on a glued enemy: bursts a rigid group (true), or clears a lone enemy's stickiness (false).</summary>
        private bool TryBurstGroup(Vector2 direction)
        {
            if (group == null)
                return false;
            if (!group.IsRigid)
            {
                LeaveGroup();
                return false;
            }
            group.Burst(this, direction);
            return true;
        }

        /// <summary>Sticks the two together if either is sticky; true if the contact is handled by the glue.</summary>
        private static bool TryStick(BodySlingEnemy a, BodySlingEnemy b)
        {
            if (a.group != null && a.group == b.group)
                return true;
            if (!a.IsSticky && !b.IsSticky)
                return false;
            if (a.State == EnemyState.Dead || b.State == EnemyState.Dead)
                return false;
            GlueGroup.Stick(a, b);
            return true;
        }

        /// <summary>A group of glued enemies; two or more members are one compound rigid body.</summary>
        public class GlueGroup
        {
            internal readonly List<BodySlingEnemy> members = new List<BodySlingEnemy>();
            private float time;
            private bool timedOut; // flight ended by maxLaunchDuration: no new flight until below the stop speed
            private int chainDepth;
            private float wallDamageReadyTime;

            public IReadOnlyList<BodySlingEnemy> Members => members;
            public int Count => members.Count;

            /// <summary>The group sticks to others until it has this many members.</summary>
            public int Capacity { get; internal set; }

            /// <summary>Internal launch speed of the members when the player's body bursts the group.</summary>
            public float BurstSpeed { get; internal set; }

            /// <summary>Tint of the members (the colour of the puddle that glued it last).</summary>
            public Color GlueColor { get; internal set; } = DefaultGlueColor;

            public int PointsLeft => Mathf.Max(0, Capacity - members.Count);
            public bool IsSticky => PointsLeft > 0;

            /// <summary>Two or more members: inert, moves as one body.</summary>
            public bool IsRigid => members.Count >= 2;

            public bool IsFlying { get; private set; }

            /// <summary>The compound body of a rigid group (null for a group of 1).</summary>
            public Rigidbody2D Body { get; private set; }

            /// <summary>Sum of the members' masses (each enemy's own body mass).</summary>
            public float Mass
            {
                get
                {
                    float sum = 0f;
                    foreach (BodySlingEnemy member in members)
                        sum += member.body.mass;
                    return sum;
                }
            }

            /// <summary>Velocity of the group (visible units/s).</summary>
            public Vector2 Velocity => Body != null ? Body.linearVelocity
                : members.Count > 0 ? members[0].Velocity : Vector2.zero;

            public Vector2 Center
            {
                get
                {
                    Vector2 sum = Vector2.zero;
                    foreach (BodySlingEnemy member in members)
                        sum += member.Position;
                    return members.Count > 0 ? sum / members.Count : sum;
                }
            }

            private BodySlingEnemySettings Settings => members[0].settings;

            // ---------- sticking ----------

            internal static void Stick(BodySlingEnemy a, BodySlingEnemy b)
            {
                Part pa = new Part(a);
                Part pb = new Part(b);

                // The contact was already resolved by the engine (a bounce), which conserves momentum:
                // the stuck pair continues with the total momentum over the total mass.
                Vector2 momentum = Vector2.zero;
                float mass = 0f;
                foreach (BodySlingEnemy member in pa.Members)
                {
                    momentum += member.body.mass * member.Velocity;
                    mass += member.body.mass;
                }
                foreach (BodySlingEnemy member in pb.Members)
                {
                    momentum += member.body.mass * member.Velocity;
                    mass += member.body.mass;
                }
                Vector2 velocity = momentum / mass;

                GlueGroup merged = a.InRigidGroup ? a.group : b.InRigidGroup ? b.group : new GlueGroup();
                merged.Capacity = Mathf.Max(pa.Capacity, pb.Capacity);
                merged.BurstSpeed = Mathf.Max(pa.BurstSpeed, pb.BurstSpeed);
                merged.GlueColor = pa.Capacity >= pb.Capacity ? pa.GlueColor : pb.GlueColor;
                bool anyFlying = pa.Flying || pb.Flying;
                merged.chainDepth = Mathf.Max(pa.Flying ? pa.ChainDepth : 0, pb.Flying ? pb.ChainDepth : 0);
                merged.time = Mathf.Max(pa.Flying ? pa.Time : 0f, pb.Flying ? pb.Time : 0f);
                merged.wallDamageReadyTime = 0f;
                if (merged.Body == null)
                    merged.CreateBody(a);

                foreach (Part part in new[] { pa, pb })
                {
                    GlueGroup old = part.Group != merged ? part.Group : null;
                    foreach (BodySlingEnemy member in part.Members)
                    {
                        if (member.groupCollider != null && member.group != merged)
                            member.groupCollider.transform.SetParent(merged.Body.transform, true); // keeps its offset
                        else if (member.groupCollider == null)
                            merged.Attach(member);
                        member.group = merged;
                        if (!merged.members.Contains(member))
                            merged.members.Add(member);
                    }
                    if (old != null)
                    {
                        old.members.Clear();
                        old.DestroyBody();
                        groups.Remove(old);
                    }
                }
                if (!groups.Contains(merged))
                    groups.Add(merged);
                merged.Body.mass = merged.Mass;
                merged.Body.linearVelocity = velocity;

                if (anyFlying)
                    BodySlingEvents.RaiseBounced();
                if (anyFlying && velocity.magnitude >= merged.members[0].VisibleStopSpeed
                              && merged.time < merged.Settings.maxLaunchDuration)
                    merged.SetFlying();
                else
                    merged.Rest();
                merged.RefreshTints();
            }

            internal void RefreshTints()
            {
                foreach (BodySlingEnemy member in members)
                    member.RefreshTint();
            }

            /// <summary>One side of a stick: a rigid group, or a single enemy (sticky alone or not glued).</summary>
            private readonly struct Part
            {
                public readonly GlueGroup Group;
                public readonly List<BodySlingEnemy> Members;
                public readonly bool Flying;
                public readonly int ChainDepth;
                public readonly float Time;
                public readonly int Capacity;
                public readonly float BurstSpeed;
                public readonly Color GlueColor;

                public Part(BodySlingEnemy enemy)
                {
                    Group = enemy.group;
                    Capacity = Group?.Capacity ?? 0;
                    BurstSpeed = Group?.BurstSpeed ?? 0f;
                    GlueColor = Group?.GlueColor ?? DefaultGlueColor;
                    if (enemy.InRigidGroup)
                    {
                        Members = new List<BodySlingEnemy>(Group.members);
                        Flying = Group.IsFlying;
                        ChainDepth = Group.chainDepth;
                        Time = Group.time;
                    }
                    else
                    {
                        Members = new List<BodySlingEnemy> { enemy };
                        Flying = enemy.State == EnemyState.Launched;
                        ChainDepth = enemy.ChainDepth;
                        Time = enemy.stateTime;
                    }
                }
            }

            // ---------- compound body ----------

            /// <summary>A new dynamic body like the enemies' own (same settings), at <paramref name="at"/>'s position.</summary>
            private void CreateBody(BodySlingEnemy at)
            {
                var bodyObject = new GameObject("GlueGroup") { layer = at.gameObject.layer };
                bodyObject.transform.position = at.Position;
                Rigidbody2D template = at.body;
                Rigidbody2D rb = bodyObject.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Dynamic;
                rb.useAutoMass = false;
                rb.gravityScale = template.gravityScale;
                rb.linearDamping = template.linearDamping;
                rb.angularDamping = template.angularDamping;
                rb.constraints = template.constraints;
                rb.collisionDetectionMode = template.collisionDetectionMode;
                rb.interpolation = template.interpolation;
                rb.sleepMode = template.sleepMode;
                Body = rb;
            }

            private void DestroyBody()
            {
                if (Body == null)
                    return;
                Body.gameObject.SetActive(false);
                Destroy(Body.gameObject);
                Body = null;
            }

            /// <summary>Puts a copy of the enemy's collider on the compound body and switches its own body off.</summary>
            private void Attach(BodySlingEnemy member)
            {
                var colliderObject = new GameObject("Member") { layer = member.gameObject.layer };
                colliderObject.transform.SetParent(Body.transform, false);
                colliderObject.transform.position = member.Position;
                CircleCollider2D own = member.circle;
                CircleCollider2D copy = colliderObject.AddComponent<CircleCollider2D>();
                copy.radius = own.radius;
                copy.offset = own.offset;
                copy.sharedMaterial = own.sharedMaterial;
                copy.includeLayers = own.includeLayers;
                copy.excludeLayers = own.excludeLayers;
                var groupCollider = colliderObject.AddComponent<BodySlingGroupCollider>();
                groupCollider.Member = member;
                groupCollider.Collider = copy;
                member.groupCollider = groupCollider;
                member.body.simulated = false;
            }

            /// <summary>Gives the enemy its own body back, where it is now, with <paramref name="velocity"/>.</summary>
            private static void Detach(BodySlingEnemy member, Vector2 velocity)
            {
                if (member.groupCollider == null)
                    return;
                Vector2 position = member.Position;
                GameObject colliderObject = member.groupCollider.gameObject;
                member.groupCollider.Member = null;
                member.groupCollider = null;
                colliderObject.SetActive(false);
                Destroy(colliderObject);

                member.transform.position = position;
                member.body.position = position;
                member.body.simulated = true;
                member.body.linearVelocity = velocity;
                member.lastVelocity = velocity;
            }

            // ---------- motion ----------

            /// <summary>Starts / ends the group's flight by its speed (the body's damping slows it).</summary>
            internal void Step(float dt)
            {
                float speed = Body.linearVelocity.magnitude;
                float stopSpeed = members[0].VisibleStopSpeed;
                if (IsFlying)
                {
                    time += dt;
                    if (speed < stopSpeed || time >= Settings.maxLaunchDuration)
                    {
                        timedOut = speed >= stopSpeed;
                        Rest();
                    }
                }
                else if (speed < stopSpeed)
                    timedOut = false;
                else if (!timedOut)
                {
                    time = 0f;
                    SetFlying();
                }
            }

            /// <summary>An impact on a member (the engine already changed the velocity): flies if fast enough.</summary>
            internal void Struck(int depth)
            {
                chainDepth = IsFlying ? Mathf.Max(chainDepth, depth) : depth;
                time = 0f;
                if (!IsFlying && Velocity.magnitude >= members[0].VisibleStopSpeed)
                    SetFlying();
                foreach (BodySlingEnemy member in members)
                    member.ChainDepth = chainDepth;
            }

            private void SetFlying()
            {
                IsFlying = true;
                timedOut = false;
                foreach (BodySlingEnemy member in members)
                {
                    member.SetState(EnemyState.Launched);
                    member.SetFlyingContacts(true);
                    member.ChainDepth = chainDepth;
                }
            }

            /// <summary>Wall contact of a member (same rules as a single enemy); the bounce applies to the whole group.</summary>
            internal void MemberTouchedWall(BodySlingEnemy member, Collision2D collision)
            {
                if (!IsFlying)
                    return;
                WallTouched?.Invoke(member, collision.collider);
                if (!IsFlying || member.group != this || !member.TryGetWallNormal(collision, out Vector2 normal))
                    return;

                float speedIntoWall = -Vector2.Dot(member.lastVelocity, normal);
                if (speedIntoWall <= 0f)
                    return;
                if (member.TierOfWallHit(speedIntoWall, ref wallDamageReadyTime, out float damage))
                    member.TakeDamage(damage, false);
                if (member.group == this && Body != null)
                    Body.linearVelocity += member.WallBounceChange(normal, speedIntoWall);
            }

            /// <summary>Ends the flight (the velocity is kept): members become inert; corpses are removed as usual.</summary>
            internal void Rest()
            {
                IsFlying = false;
                foreach (BodySlingEnemy member in new List<BodySlingEnemy>(members))
                    if (member.health.IsDead)
                        member.Remove(); // leaves the group

                if (IsRigid)
                    foreach (BodySlingEnemy member in members)
                    {
                        member.SetState(EnemyState.Stuck);
                        member.SetFlyingContacts(false);
                    }
                else if (members.Count == 1)
                    members[0].EndLaunch(); // the last one alone: stands, then walks again
                RefreshTints();
            }

            /// <summary>A member left (removed or destroyed): it gets its own body back.</summary>
            internal void Leave(BodySlingEnemy member)
            {
                members.Remove(member);
                Detach(member, Velocity);
                AfterMembersLeft();
            }

            /// <summary>Fewer than two members left: the last one goes on alone (still in a group of 1, keeping the capacity).</summary>
            private void AfterMembersLeft()
            {
                if (members.Count == 0)
                {
                    DestroyBody();
                    groups.Remove(this);
                    return;
                }
                if (members.Count > 1)
                {
                    if (Body != null) // null when the scene is unloading
                        Body.mass = Mass;
                    return;
                }

                BodySlingEnemy last = members[0];
                Detach(last, Velocity);
                DestroyBody();
                if (IsFlying)
                {
                    last.SetState(EnemyState.Launched);
                    last.stateTime = time;
                    last.ChainDepth = chainDepth;
                    last.wallDamageReadyTime = wallDamageReadyTime;
                }
                else if (last.State == EnemyState.Stuck)
                {
                    last.SetState(EnemyState.Stagger);
                    last.SetFlyingContacts(false);
                    last.staggerDuration = last.settings.postLaunchStagger;
                }
                IsFlying = false;
            }

            // ---------- burst ----------

            /// <summary>Removes the compound body and launches every member away from the group's centre.</summary>
            internal void Burst(BodySlingEnemy hitMember, Vector2 hitDirection)
            {
                Vector2 center = Center;
                groups.Remove(this);
                var burst = new List<BodySlingEnemy>(members);
                members.Clear();
                IsFlying = false;
                foreach (BodySlingEnemy member in burst)
                {
                    Vector2 outward = member.Position - center;
                    Detach(member, Vector2.zero);
                    member.group = null;
                    member.RefreshTint();
                    if (member.State == EnemyState.Dead)
                        continue;
                    Vector2 direction = outward.sqrMagnitude > 0.0001f ? outward.normalized
                        : member == hitMember ? hitDirection.normalized : Random.insideUnitCircle.normalized;
                    member.Launch(direction * (BurstSpeed * member.settings.visibleSpeedFactor), 0);
                }
                DestroyBody();
            }
        }
    }
}
