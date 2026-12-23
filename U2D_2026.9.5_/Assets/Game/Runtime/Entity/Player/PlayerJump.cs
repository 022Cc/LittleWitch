using LittleWitch.Game.Data.Config;
using UnityEngine;
using static LittleWitch.Game.Entity.Player.PlayerController;

namespace LittleWitch.Game.Entity.Player
{
    internal sealed class PlayerJump
    {
        readonly float shortHeight, gravity, jumpSpeed, wallSlideSpeed, wallJumpPushSpeed;
        readonly float wallJumpSpeed, wallBrakeTime, coyoteTime, jumpBuffer;

        public PlayerJump(in ConfigPlayer.Values settings)
        {
            float jumpHeight = settings.JumpHeight * H;
            shortHeight = settings.ShortHeight * H;
            gravity = 2f * jumpHeight / (settings.ApexTime * settings.ApexTime);
            jumpSpeed = gravity * settings.ApexTime;
            wallSlideSpeed = settings.WallSlideSpeed * H;
            wallJumpPushSpeed = settings.WallJumpPushSpeed * H;
            wallJumpSpeed = Mathf.Sqrt(2f * gravity * settings.WallJumpHeight * H);
            wallBrakeTime = settings.WallBrakeTime;
            coyoteTime = settings.CoyoteTime;
            jumpBuffer = settings.JumpBuffer;
        }

        // 同侧墙可能由几块相接的矩形组成。越过接缝不能刷新蹬墙资格。
        private int lastLaunchNormal, recentWallNormal;
        private bool steeringAfterWallJump, variableJump, jumpReleased;
        private float jumpOrigin;
        private float jumpUntil = -1f, groundedUntil = -1f, wallUntil = -1f;
        public int Grip { get; private set; }
        public bool OnWall => Grip != 0;
        public bool FromWall => lastLaunchNormal != 0;

        public void Read(bool pressed, bool released, float now, float step)
        {
            // 缓存设为零时也要把按下传给下一次物理更新。
            if (pressed) jumpUntil = now + Mathf.Max(jumpBuffer, step);
            if (variableJump && released) jumpReleased = true;
        }

        public void ClearBuffer() => jumpUntil = -1f;

        // 非零返回值是蹬墙方向。它优先于本步的普通起跳。
        public int Prepare(Vector2 velocity, float movement, bool grounded, bool recovering,
            int wallNormal, float now, out bool launch)
        {
            if (grounded)
            {
                groundedUntil = now + coyoteTime;
                lastLaunchNormal = recentWallNormal = 0;
                wallUntil = -1;
                steeringAfterWallJump = variableJump = false;
            }

            // Ignore a lingering contact on the first step away from a wall.
            bool touching = !grounded && wallNormal != 0 && velocity.x * wallNormal <= 0f;
            Grip = touching && movement * wallNormal < 0f ? wallNormal : 0;
            if (OnWall)
            {
                steeringAfterWallJump = false;
                recentWallNormal = wallNormal;
                wallUntil = now + coyoteTime;
            }

            bool jump = !recovering && now <= jumpUntil + 0.00001f;
            launch = jump && now <= groundedUntil + 0.00001f;
            if (jump && !launch)
            {
                // Accept a turn toward the other wall just before the jump press.
                if (!touching && now <= wallUntil + 0.00001f && movement * recentWallNormal > 0f)
                {
                    wallNormal = recentWallNormal;
                    touching = true;
                }
                if (touching && wallNormal != lastLaunchNormal)
                    return wallNormal;
            }
            return 0;
        }

        public Vector2 Kick(int normal, float step)
        {
            End();
            lastLaunchNormal = normal;
            steeringAfterWallJump = true;
            return new Vector2(normal * wallJumpPushSpeed, wallJumpSpeed - gravity * step * 0.5f);
        }

        public float Vertical(float height, float speed, bool grounded, bool launch, bool held, float dt)
        {
            // Rigidbody velocity is the average over one step. At takeoff subtract
            // half a step of gravity, then one full step per subsequent interval.
            float vertical = grounded ? 0f : speed - gravity * dt;
            if (launch)
            {
                End();
                jumpOrigin = height;
                variableJump = true;
                vertical = jumpSpeed - gravity * dt * 0.5f;
            }
            if (variableJump && (jumpReleased || !held))
            {
                float remaining = Mathf.Max(0f, shortHeight - (height - jumpOrigin));
                float cut = Mathf.Sqrt(2f * gravity * remaining) - gravity * dt * 0.5f;
                vertical = Mathf.Min(vertical, cut);
                variableJump = false;
            }
            if (vertical <= 0f) variableJump = false;
            if (OnWall && vertical <= 0f) vertical = -wallSlideSpeed;
            return vertical;
        }

        public float Steer(float current, float target, float dt)
        {
            // 抓住后只保留沿墙方向的运动，避免每步向墙内跑再被求解器推回。
            if (Grip * target < 0f) return 0f;
            if (!steeringAfterWallJump) return target;

            // Brake through zero before steering back toward the launch wall.
            if (current * target > 0f) return target;
            float next = Mathf.MoveTowards(current, 0f, wallJumpPushSpeed * dt / wallBrakeTime);
            if (Mathf.Abs(next) < 0.0001f)
            {
                steeringAfterWallJump = false;
                return 0f;
            }
            return next;
        }

        public void End(bool landed = false)
        {
            jumpUntil = groundedUntil = wallUntil = -1f;
            Grip = 0;
            recentWallNormal = 0;
            steeringAfterWallJump = variableJump = jumpReleased = false;
            if (landed) lastLaunchNormal = 0;
        }
    }
}
