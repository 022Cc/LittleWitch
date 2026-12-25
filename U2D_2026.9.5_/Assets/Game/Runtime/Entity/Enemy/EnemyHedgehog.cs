using LittleWitch.Game.Core;
using UnityEngine;
using Pose = LittleWitch.Game.Entity.Enemy.EnemyHedgehogCycle.Pose;
using static LittleWitch.Game.World.Room.RoomTracker;

namespace LittleWitch.Game.Entity.Enemy
{
    internal sealed class EnemyHedgehog : MonoBehaviour
    {
        [SerializeField] internal Animator animator;
        [SerializeField] internal SpriteRenderer body, shadow, back, front, spark;
        [SerializeField] internal SpriteRenderer[] quills;
        [SerializeField] internal AudioSource clang;
        [SerializeField] internal float[] travel;
        [SerializeField] Color flashColor = Color.white;
        [SerializeField, Range(0,1)] float flashStrength = .95f;
        [SerializeField] float upperFlash = .08f, downFlash = .10f;
        static readonly int MainTex = Shader.PropertyToID("_MainTex"),
            Flash = Shader.PropertyToID("_Flash"), Tint = Shader.PropertyToID("_FlashColor"),
            Fade = Shader.PropertyToID("_Dissolve");
        static readonly int[] Clips = System.Array.ConvertAll(System.Enum.GetNames(typeof(Pose)), n => Animator.StringToHash("Base Layer." + n));
        const float Ppu = 268, Span = 1053 / Ppu;
        readonly EnemyHedgehogCycle cycle = new();
        readonly bool[] spent = new bool[3];
        MaterialPropertyBlock properties;
        Transform target;
        Vector3 home, launch, sparkPoint;
        float offset, recoil, recoilTime, flash, sparkTime, flight;
        int shotDirection;
        uint blockedSwing;

        internal bool Blocked(uint swing, Vector3 point)
        {
            if (swing != 0 && swing == blockedSwing) return true;
            if (!cycle.Guarding) return false;
            blockedSwing = swing;
            Spark(point, false);
            if (clang) CoreEntry.Audio?.PlayEffect(clang.clip, clang.volume);
            return true;
        }

        internal void Restart(Transform enemy, Vector3 origin)
        {
            target = enemy;
            home = origin;
            cycle.Reset();
            properties ??= new MaterialPropertyBlock();
            offset = recoil = recoilTime = flash = sparkTime = flight = 0;
            blockedSwing = 0;
            spark.enabled = false;
            foreach (var quill in quills) quill.enabled = false;
            animator.speed = 0;
            Sample();
        }

        void OnDestroy() => cycle.Dispose();

        void Spark(Vector3 point, bool heavy)
        {
            sparkPoint = point;
            sparkTime = .12f;
            spark.enabled = true;
            spark.transform.position = point;
            spark.transform.localScale = Vector3.one * (heavy ? 1.4f : 1);
        }

        internal void Hit(bool lethal, bool heavy, int facing, Vector3 point)
        {
            if (lethal && cycle.Action == Pose.Curl)
                animator.transform.localScale = new Vector3(-cycle.Direction,1,1);
            cycle.Hit(lethal, heavy);
            flash = heavy ? downFlash : upperFlash;
            Spark(point, heavy);
            if (cycle.Stun > 0)
            {
                recoil = facing * (heavy ? .12f : .05f) * H;
                recoilTime = cycle.Stun;
            }
            else recoilTime = 0;
            Sample();
        }

        void Sample()
        {
            if (!cycle.Dead)
            {
                float frame = Mathf.Min(63, cycle.Frame);
                int i = (int)frame;
                float distance = Mathf.Lerp(travel[i], travel[Mathf.Min(i+1,63)], frame-i) / Ppu;
                target.position = home + Vector3.right * (cycle.Direction * (distance - Span/2) + offset);
            }
            // 动作图的去程从向右蜷起，到向左舒展。死亡图原画面朝左。
            if (!cycle.Dead) animator.transform.localScale = new Vector3(cycle.Direction,1,1);
            animator.Play(Clips[(int)cycle.Action], 0, cycle.Normalized);
            animator.Update(0);
            properties.SetColor(Tint, flashColor);
            properties.SetFloat(Fade, cycle.Dissolve);
            properties.SetFloat(Flash, flash > 0 ? flashStrength : 0);
            ApplyFeedback(body);
            properties.SetFloat(Flash, 0);
            ApplyFeedback(shadow);
            ApplyFeedback(front);
            ApplyFeedback(back);
            if (spark.enabled)
            {
                spark.transform.position = sparkPoint;
                spark.color = new Color(1,1,1,Mathf.Clamp01(sparkTime / .06f));
                spark.enabled = sparkTime > 0;
            }
        }

        // 同一材质的各层来自不同图集。Animator 换帧后，属性块要带上本层的当前贴图。
        void ApplyFeedback(SpriteRenderer layer)
        {
            var sprite = layer.sprite;
            if (!sprite)
            {
                layer.SetPropertyBlock(null);
                return;
            }
            properties.SetTexture(MainTex, sprite.texture);
            layer.SetPropertyBlock(properties);
        }

        internal bool Advance(float time, Bounds player, bool canHurt)
        {
            bool hit = false;
            while (time > 0)
            {
                float dt = Mathf.Min(.01f,time);
                time -= dt;
                flash -= dt;
                sparkTime -= dt;
                if (recoilTime > 0)
                {
                    float part = Mathf.Min(dt, recoilTime);
                    float shift = recoil * part / recoilTime;
                    offset = Mathf.Clamp(offset + shift, -.3f*H, .3f*H);
                    recoil -= shift;
                    recoilTime -= part;
                }
                if (flight > 0 && Fly(dt, player, canHurt && !hit)) hit = true;
                if (cycle.Tick(dt))
                {
                    launch = target.position - Vector3.up * (.3f * H);
                    shotDirection = cycle.Direction;
                    flight = .001f;
                    System.Array.Clear(spent,0,spent.Length);
                }
            }
            Sample();
            if (flight > 0) Fly(0,player,false);
            if (cycle.Finished && flight <= 0) target.gameObject.SetActive(false);
            return hit;
        }

        // 发射时固定世界坐标。三根金刺各自判定一次，落地和死亡碎刺均无伤害。
        bool Fly(float dt, Bounds player, bool canHurt)
        {
            bool hit = false;
            flight += dt;
            for (int i=0;i<3;i++)
            {
                var q = quills[i];
                float duration = i == 1 ? 1.03f : .96f;
                float t = Mathf.Min(flight/duration,1);
                float dx = i == 0 ? -370 : i == 1 ? -210 : 220;
                float x = (i-1)*64 + dx*t;
                float start = i == 1 ? 245 : 224;
                float height = i == 1 ? 402 : 326;
                float y = Mathf.Lerp(start,34,t) + 4*height*t*(1-t);
                float angle = Mathf.Atan2(-dx,34-start + 4*height*(1-2*t)) * Mathf.Rad2Deg;
                q.transform.position = launch + new Vector3(shotDirection*x,y,0)/Ppu;
                q.transform.rotation = Quaternion.Euler(0,0,shotDirection*angle - 9);
                q.enabled = !spent[i] && flight < duration+.22f;
                if (canHurt && !hit && t < 1 && q.enabled && player.SqrDistance(q.transform.position) <= .01f)
                {
                    hit = spent[i] = true;
                    q.enabled = false;
                }
            }
            if (flight >= 1.25f) flight = 0;
            return hit;
        }
    }
}
