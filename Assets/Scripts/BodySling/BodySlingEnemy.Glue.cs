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
    ///   inert (no wandering, state <see cref="EnemyState.Stuck"/>), moved only when hit, as one body
    ///   with the launched-flight rules of a single enemy (linear decay, wall bounces of the touching
    ///   member, chain impacts, Bounced events), then it stays where it stopped.
    /// - A stick during a flight replaces the impact: no damage, no launch; the merged group goes on
    ///   with the members' average velocity (equal masses) and one Bounced event is raised.
    /// - The player's body hitting a member bursts the group: it dissolves (no stickiness left) and
    ///   every member is launched straight away from the group's centre at the group's burst speed;
    ///   the member that was hit also takes the body hit's damage. A sticky enemy alone just loses its
    ///   stickiness and is launched as usual.
    /// - A member killed in flight stays in the group until it stops, then is removed as usual.
    /// - Tint: a glued enemy's sprite takes the puddle's colour while its group has stick points left,
    ///   a fainter version (halfway to its own colour) with none left, and its own colour again once it
    ///   is out of any group. The dead colour wins over both.
    /// - Mass: see the mass section below.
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
        private Color untintedColor;
        private bool untintedColorKnown;

        /// <summary>The glue group of this enemy, or null if it was never glued (or its group burst).</summary>
        public GlueGroup Group => group;

        /// <summary>Sticky enemy, or member of a group with stick points left.</summary>
        public bool IsSticky => group != null && group.IsSticky;

        private bool InRigidGroup => group != null && group.IsRigid;

        // ---------- mass ----------
        // Every enemy has mass 1; a rigid group's mass is its member count. The reference's impact
        // rules are written for equal masses. For unequal ones the impulse exchanged is scaled like a
        // physical collision's, by the reduced mass relative to the equal case: 2·m1·m2 / (m1 + m2).
        // So the struck one's speed change is x 2·ms / (ms + mo) and the striker's x 2·mo / (ms + mo);
        // both are 1 for equal masses, which leaves the reference's numbers untouched. Sticking keeps
        // momentum (count-weighted average velocity). Walls are immovable: no mass involved.

        /// <summary>1 for an enemy, the member count for a rigid group.</summary>
        public float Mass => InRigidGroup ? group.Count : 1f;

        /// <summary>Scales the launch passed on to <paramref name="target"/> (1 for equal masses).</summary>
        private static float TargetMassFactor(BodySlingEnemy striker, BodySlingEnemy target) =>
            2f * striker.Mass / (striker.Mass + target.Mass);

        /// <summary>
        /// The striker's velocity change along the normal (to <paramref name="reboundSpeed"/>) and its
        /// sideways loss, scaled by 2·mo / (ms + mo): a heavier striker is turned less, a lighter one more.
        /// </summary>
        private void MassAdjustRebound(BodySlingEnemy other, Vector2 normal, ref float reboundSpeed, ref float sidewaysKeep)
        {
            float share = 2f * other.Mass / (Mass + other.Mass);
            float normalSpeed = Vector2.Dot(velocity, normal);
            reboundSpeed = normalSpeed + (reboundSpeed - normalSpeed) * share;
            sidewaysKeep = 1f - (1f - sidewaysKeep) * share;
        }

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

        private static void StepGlue(float dt)
        {
            groupsToStep.Clear();
            groupsToStep.AddRange(groups);
            foreach (GlueGroup g in groupsToStep)
            {
                if (!g.IsRigid || !groups.Contains(g))
                    continue;
                if (g.IsFlying)
                    g.StepFlight(dt);
                else
                    g.PushOutOfWalls();
            }
            GluePuddle.CheckAll(active);
        }

        /// <summary>Leaves the group (death or removal); a group left with one enemy lets it go on alone.</summary>
        private void LeaveGroup()
        {
            if (group == null)
                return;
            GlueGroup g = group;
            group = null;
            g.members.Remove(this);
            g.AfterMembersLeft();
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

        /// <summary>
        /// <paramref name="mover"/> (the flying or walking one) touches <paramref name="other"/>.
        /// Sticks them together if either is sticky; true if the contact is handled by the glue.
        /// </summary>
        private static bool TryStick(BodySlingEnemy mover, BodySlingEnemy other)
        {
            if (mover.group != null && mover.group == other.group)
                return true;
            if (!mover.IsSticky && !other.IsSticky)
                return false;
            if (mover.State == EnemyState.Dead || other.State == EnemyState.Dead)
                return false;
            GlueGroup.Stick(mover, other);
            return true;
        }

        /// <summary>A group of glued enemies; two or more members move as one rigid body.</summary>
        public class GlueGroup
        {
            internal readonly List<BodySlingEnemy> members = new List<BodySlingEnemy>();
            private Vector2 velocity;
            private float time;
            private int chainDepth;
            private int enemiesHit;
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

            /// <summary>Internal velocity of a flying rigid group (like <see cref="BodySlingEnemy.Velocity"/>).</summary>
            public Vector2 Velocity => velocity;

            public Vector2 Center
            {
                get
                {
                    Vector2 sum = Vector2.zero;
                    foreach (BodySlingEnemy member in members)
                        sum += member.position;
                    return members.Count > 0 ? sum / members.Count : sum;
                }
            }

            private BodySlingEnemySettings Settings => members[0].settings;

            // ---------- sticking ----------

            internal static void Stick(BodySlingEnemy mover, BodySlingEnemy other)
            {
                Part a = new Part(mover);
                Part b = new Part(other);

                // Back off to touching (the mover's side moves).
                Vector2 offset = mover.position - other.position;
                float distance = offset.magnitude;
                float contactDistance = mover.Radius + other.Radius;
                if (distance > 0.0001f && distance < contactDistance)
                    a.Translate(offset / distance * (contactDistance - distance));

                GlueGroup merged = mover.InRigidGroup ? mover.group : other.InRigidGroup ? other.group : new GlueGroup();
                merged.Capacity = Mathf.Max(a.Capacity, b.Capacity);
                merged.BurstSpeed = Mathf.Max(a.BurstSpeed, b.BurstSpeed);
                merged.GlueColor = a.Capacity >= b.Capacity ? a.GlueColor : b.GlueColor;
                int total = a.Members.Count + b.Members.Count;
                Vector2 averageVelocity = (a.Velocity * a.Members.Count + b.Velocity * b.Members.Count) / total;
                bool anyFlying = a.Flying || b.Flying;
                merged.chainDepth = Mathf.Max(a.Flying ? a.ChainDepth : 0, b.Flying ? b.ChainDepth : 0);
                merged.time = Mathf.Max(a.Flying ? a.Time : 0f, b.Flying ? b.Time : 0f);
                merged.enemiesHit = 0;
                merged.wallDamageReadyTime = 0f;

                foreach (Part part in new[] { a, b })
                {
                    if (part.Group != null && part.Group != merged)
                        groups.Remove(part.Group);
                    foreach (BodySlingEnemy member in part.Members)
                    {
                        member.group = merged;
                        if (!merged.members.Contains(member))
                            merged.members.Add(member);
                    }
                }
                if (!groups.Contains(merged))
                    groups.Add(merged);

                if (anyFlying)
                    BodySlingEvents.RaiseBounced();
                if (anyFlying && averageVelocity.magnitude >= merged.Settings.stopSpeed
                              && merged.time < merged.Settings.maxLaunchDuration)
                    merged.SetFlying(averageVelocity);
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
                public readonly Vector2 Velocity;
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
                        Velocity = Flying ? Group.velocity : Vector2.zero;
                        ChainDepth = Group.chainDepth;
                        Time = Group.time;
                    }
                    else
                    {
                        Members = new List<BodySlingEnemy> { enemy };
                        Flying = enemy.State == EnemyState.Launched;
                        Velocity = Flying ? enemy.velocity : Vector2.zero;
                        ChainDepth = enemy.ChainDepth;
                        Time = enemy.stateTime;
                    }
                }

                public void Translate(Vector2 delta)
                {
                    foreach (BodySlingEnemy member in Members)
                        member.position += delta;
                }
            }

            // ---------- flight ----------

            private void SetFlying(Vector2 launchVelocity)
            {
                IsFlying = true;
                velocity = launchVelocity;
                foreach (BodySlingEnemy member in members)
                {
                    member.SetState(EnemyState.Launched);
                    member.velocity = velocity;
                    member.ChainDepth = chainDepth;
                }
            }

            /// <summary>A launch passed on by an impact on a member (same rules as for a single enemy).</summary>
            internal void TakeLaunch(Vector2 launchVelocity, int depth)
            {
                if (!IsFlying)
                {
                    chainDepth = depth;
                    time = 0f;
                    enemiesHit = 0;
                    wallDamageReadyTime = 0f;
                    SetFlying(launchVelocity);
                    return;
                }

                float max = Settings.maxChainSpeed;
                Vector2 redirected = velocity * RelaunchKeptVelocity + launchVelocity;
                chainDepth = Mathf.Max(chainDepth, depth);
                time = 0f;
                SetFlying(new Vector2(Mathf.Clamp(redirected.x, -max, max), Mathf.Clamp(redirected.y, -max, max)));
            }

            internal void StepFlight(float dt)
            {
                BodySlingEnemySettings settings = Settings;
                time += dt;
                velocity = Vector2.MoveTowards(velocity, Vector2.zero, settings.deceleration * dt);

                float smallestRadius = float.MaxValue;
                foreach (BodySlingEnemy member in members)
                    smallestRadius = Mathf.Min(smallestRadius, member.Radius);
                float move = velocity.magnitude * settings.visibleSpeedFactor * dt;
                int steps = Mathf.Max(1, Mathf.CeilToInt(move / (smallestRadius * MaxMovePerRadius)));
                for (int i = 0; i < steps; i++)
                {
                    Translate(velocity * (settings.visibleSpeedFactor * dt / steps));
                    BounceOffWalls();
                    SyncMembers();
                    if (HitOverlappingEnemies())
                        return; // stuck to something: the merged group goes on from the next step
                }

                if (velocity.magnitude < settings.stopSpeed || time >= settings.maxLaunchDuration)
                    Rest();
            }

            private void Translate(Vector2 delta)
            {
                foreach (BodySlingEnemy member in members)
                    member.position += delta;
            }

            private void SyncMembers()
            {
                foreach (BodySlingEnemy member in members)
                {
                    member.velocity = velocity;
                    member.ChainDepth = chainDepth;
                }
            }

            /// <summary>Wall contacts of every member reflect the whole group (same rules as a single enemy).</summary>
            private void BounceOffWalls()
            {
                BodySlingEnemySettings settings = Settings;
                foreach (BodySlingEnemy member in members)
                {
                    int count = Physics2D.OverlapCircle(member.position, member.Radius, wallFilter, wallHits);
                    for (int i = 0; i < count; i++)
                    {
                        if (!member.TryGetWallContact(wallHits[i], out Vector2 normal, out float penetration))
                            continue;
                        Translate(normal * penetration);
                        WallTouched?.Invoke(member, wallHits[i]);

                        float speedIntoWall = -Vector2.Dot(velocity, normal);
                        if (speedIntoWall <= 0f)
                            continue;

                        ImpactTier tier = settings.TierOf(speedIntoWall);
                        if (tier != ImpactTier.None)
                        {
                            BodySlingEvents.RaiseBounced();
                            if (clock >= wallDamageReadyTime)
                            {
                                member.TakeDamage(settings.wallDamage.For(tier), false);
                                wallDamageReadyTime = clock + settings.wallDamageCooldown;
                            }
                        }
                        velocity += normal * ((1f + settings.wallBounce) * speedIntoWall);
                    }
                }
            }

            /// <summary>Impacts (or sticks) of the members with other enemies; true if the group stuck to something.</summary>
            private bool HitOverlappingEnemies()
            {
                for (int m = 0; m < members.Count; m++)
                {
                    BodySlingEnemy member = members[m];
                    foreach (BodySlingEnemy other in active)
                    {
                        if (other == member || other.group == this || other.State == EnemyState.Dead)
                            continue;
                        Vector2 offset = member.position - other.position;
                        float distance = offset.magnitude;
                        float contactDistance = member.Radius + other.Radius;
                        if (distance >= contactDistance || distance < 0.0001f)
                            continue;
                        if (TryStick(member, other))
                            return true;
                        if (!member.IsPairReady(other))
                            continue;

                        // The touching member strikes with the group's velocity; the group follows its result.
                        member.enemiesHit = enemiesHit;
                        Vector2 before = member.position;
                        member.Impact(other, offset / distance, contactDistance);
                        Vector2 shift = member.position - before;
                        member.position = before;
                        Translate(shift);
                        velocity = member.velocity;
                        enemiesHit = member.enemiesHit;
                        SyncMembers();
                    }
                }
                return false;
            }

            /// <summary>
            /// A group at rest is blocked like walking enemies (Obstacle and SlowWall): each member's
            /// overlap pushes the whole group out, e.g. when a flight through a slow wall stops inside it.
            /// </summary>
            internal void PushOutOfWalls()
            {
                foreach (BodySlingEnemy member in members)
                {
                    int count = Physics2D.OverlapCircle(member.position, member.Radius, walkingWallFilter, wallHits);
                    for (int i = 0; i < count; i++)
                        if (member.TryGetWallContact(wallHits[i], out Vector2 normal, out float penetration))
                            Translate(normal * penetration);
                }
            }

            /// <summary>Stops: members become inert; corpses are removed as usual.</summary>
            internal void Rest()
            {
                IsFlying = false;
                velocity = Vector2.zero;
                for (int i = members.Count - 1; i >= 0; i--)
                {
                    BodySlingEnemy member = members[i];
                    member.velocity = Vector2.zero;
                    if (member.health.IsDead)
                    {
                        member.SetState(EnemyState.Dead);
                        member.group = null;
                        members.RemoveAt(i);
                    }
                    else
                        member.SetState(EnemyState.Stuck);
                }
                AfterMembersLeft();
                RefreshTints();
            }

            /// <summary>Fewer than two members left: the last one goes on alone (still in a group of 1, keeping the capacity).</summary>
            internal void AfterMembersLeft()
            {
                if (members.Count == 0)
                {
                    groups.Remove(this);
                    return;
                }
                if (members.Count > 1)
                    return;

                BodySlingEnemy last = members[0];
                if (IsFlying)
                {
                    last.SetState(EnemyState.Launched);
                    last.stateTime = time;
                    last.velocity = velocity;
                    last.ChainDepth = chainDepth;
                    last.enemiesHit = enemiesHit;
                    last.wallDamageReadyTime = wallDamageReadyTime;
                }
                else if (last.State == EnemyState.Stuck)
                {
                    last.SetState(EnemyState.Stagger);
                    last.staggerDuration = last.settings.postLaunchStagger;
                }
                IsFlying = false;
                velocity = Vector2.zero;
            }

            // ---------- burst ----------

            /// <summary>Dissolves the group and launches every member away from its centre.</summary>
            internal void Burst(BodySlingEnemy hitMember, Vector2 hitDirection)
            {
                Vector2 center = Center;
                groups.Remove(this);
                var burst = new List<BodySlingEnemy>(members);
                members.Clear();
                IsFlying = false;
                foreach (BodySlingEnemy member in burst)
                {
                    member.group = null;
                    member.RefreshTint();
                    if (member.State == EnemyState.Dead)
                        continue;
                    Vector2 outward = member.position - center;
                    Vector2 direction = outward.sqrMagnitude > 0.0001f ? outward.normalized
                        : member == hitMember ? hitDirection.normalized : Random.insideUnitCircle.normalized;
                    member.Launch(direction * BurstSpeed, 0);
                }
            }
        }
    }
}
