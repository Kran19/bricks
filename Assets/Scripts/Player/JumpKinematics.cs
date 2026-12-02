using UnityEngine;

namespace AmazingBricks
{
    /// <summary>
    /// Closed-form model of the one-touch jump. Each tap sets velocity to (±vx·s, vy·s) and gravity is g·s²,
    /// so the arc geometry is identical at every speed multiplier s; only the playback rate changes.
    /// Shared by <see cref="PlayerPhysics"/>, the pattern generator and the fairness validator.
    /// </summary>
    public readonly struct JumpKinematics
    {
        public readonly float horizontalSpeed;
        public readonly float verticalSpeed;
        public readonly float gravity;
        public readonly float maxFallSpeed;
        public readonly float speedMultiplier;

        public JumpKinematics(float vx, float vy, float gravityAcceleration, float maxFall, float speed)
        {
            speedMultiplier = Mathf.Max(0.01f, speed);
            horizontalSpeed = vx * speedMultiplier;
            verticalSpeed = vy * speedMultiplier;
            gravity = gravityAcceleration * speedMultiplier * speedMultiplier;
            maxFallSpeed = maxFall * speedMultiplier;
        }

        public static JumpKinematics FromConfig(GameConfig config, float speedMultiplier)
        {
            float vx = config != null ? config.jumpHorizontalVelocity : 3.35f;
            float vy = config != null ? config.jumpVerticalVelocity : 8.4f;
            float gScale = config != null ? config.gravityScale : 2.95f;
            float maxFall = config != null ? config.maxFallSpeed : 13.5f;
            return new JumpKinematics(vx, vy, Mathf.Abs(Physics2D.gravity.y) * gScale, maxFall, speedMultiplier);
        }

        /// <summary>Height gained from a tap to the apex (independent of speed multiplier).</summary>
        public float ApexHeight => verticalSpeed * verticalSpeed / (2f * gravity);

        /// <summary>Seconds from a tap to the apex.</summary>
        public float TimeToApex => verticalSpeed / gravity;

        /// <summary>
        /// Horizontal distance travelled while rising through a band of height <paramref name="height"/>
        /// immediately after a fresh tap. Returns +∞ if the band is taller than the apex height.
        /// </summary>
        public float HorizontalTravelThroughBand(float height)
        {
            // vy t - ½ g t² = h  ->  t = (vy - sqrt(vy² - 2 g h)) / g
            float disc = verticalSpeed * verticalSpeed - 2f * gravity * height;
            if (disc < 0f) return float.PositiveInfinity;
            float t = (verticalSpeed - Mathf.Sqrt(disc)) / gravity;
            return horizontalSpeed * t;
        }

        /// <summary>Average climb speed when tapping at or faster than apex (bounded by human tap interval).</summary>
        public float ClimbSpeed(float tapInterval)
        {
            float t = Mathf.Min(tapInterval, TimeToApex);
            return verticalSpeed - 0.5f * gravity * t;
        }
    }
}
