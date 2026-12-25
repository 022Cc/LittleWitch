using UnityEngine;

namespace LittleWitch.Game.Entity.Player
{
    // 锁定乘梯期间，轿厢和乘客共用下一物理步的台面位置。
    internal sealed class PlayerLift
    {
        readonly Rigidbody2D body;
        readonly PlayerMotor motor;
        BoxCollider2D deck;
        bool solidAtStart, solidAtEnd;
        Vector2 start, end;
        float halfHeight, startX, duration, elapsed;
        internal Rigidbody2D Car { get; private set; }
        internal bool Active => Car != null;

        internal PlayerLift(Rigidbody2D body, PlayerMotor motor)
        {
            this.body = body;
            this.motor = motor;
        }

        internal void Begin(Rigidbody2D car, Vector2 from, Vector2 to, float halfHeight, float duration, bool solidAtEnd)
        {
            Car = car;
            Car.interpolation = body.interpolation;
            deck = car.GetComponent<BoxCollider2D>();
            // 下站可能由连续地板承重，离站时让梯板重新参与正常碰撞。
            solidAtStart = deck.enabled;
            deck.enabled = true;
            this.solidAtEnd = solidAtEnd;
            start = from;
            end = to;
            this.halfHeight = halfHeight;
            startX = body.position.x;
            this.duration = duration;
            elapsed = 0;
        }

        internal static (Vector2 car, float centerX) Targets(Vector2 from, Vector2 to,
            float halfHeight, float startX, float t)
        {
            float y = Mathf.SmoothStep(from.y, to.y, t);
            float x = Mathf.SmoothStep(startX, to.x, t * 3);
            return (new Vector2(to.x, y - halfHeight), x);
        }

        internal bool Step(float dt)
        {
            // 上一步提交的终点已完成物理模拟，才交还移动控制。
            if (elapsed >= duration)
            {
                End(solidAtEnd);
                return true;
            }
            elapsed = Mathf.Min(elapsed + dt, duration);
            var target = Targets(start, end, halfHeight, startX, elapsed / duration);
            var velocity = (target.car - Car.position) / dt;
            float centerSpeed = (target.centerX - body.position.x) / dt - velocity.x;
            Car.MovePosition(target.car);
            // 脚底跟随台面，角色自身仅向中心靠拢。井壁和地面仍由普通接触规则约束。
            motor.Move(new Vector2(centerSpeed, 0), deck, velocity);
            return false;
        }

        internal void Cancel() => End(solidAtStart);

        void End(bool solid)
        {
            if (deck) deck.enabled = solid;
            if (Active && body && body.simulated && body.gameObject.activeInHierarchy)
                motor.Move(Vector2.zero, deck);
            Car = null;
            deck = null;
        }
    }
}
