using UnityEngine;
using LittleWitch.Game;
using LittleWitch.Game.Config;
using static SpellPractice.ForestRooms;

namespace SpellPractice
{
    internal sealed class ForestCamera
    {
        readonly ForestRooms rooms;
        readonly Camera sceneCamera;
        readonly SpellPracticePlayer player;
        readonly Rigidbody2D body;
        readonly ForestUpper upper;
        readonly ForestCity city;
        readonly bool branches;
        readonly float rightEdge;
        readonly ConfigCamera.Values tuning;
        readonly WorldCameraMotion motion;
        bool reset;
        public ForestCamera(ForestRooms rooms, Camera sceneCamera, SpellPracticePlayer player,
            ForestUpper upper, ForestCity city, bool branches)
        {
            this.rooms = rooms;
            this.sceneCamera = sceneCamera;
            this.player = player;
            this.upper = upper;
            this.city = city;
            this.branches = branches;
            for (int i = 0; i < rooms.Count; i++) rightEdge = Mathf.Max(rightEdge,rooms.Bounds(i).xMax);
            body = player.GetComponent<Rigidbody2D>();
            tuning = ConfigCamera.Load();
            motion = new WorldCameraMotion(tuning, GameEntry.PlayerSettings.RunSpeed);
        }

        public void ResetVelocity() => reset = true;

        // 从可蹬墙的内侧边缘找井心。跨房间或经过同一面墙的拼接处也使用同一个中心。
        float? ShaftCenter(Vector2 p)
        {
            var walls = rooms.Rock?.Walls;
            if (walls == null || tuning.ShaftWidth <= 0 || rooms.Room < RockRoute.First ||
                rooms.Room >= DesertRoute.First) return null;
            Vector2 middle = rooms.Point(p.x,p.y-.39f);
            float left = float.NegativeInfinity, right = float.PositiveInfinity;
            foreach (var wall in walls)
            {
                if (!wall || !wall.isActiveAndEnabled) continue;
                var box = wall.bounds;
                if (middle.y < box.min.y-.2f*H || middle.y > box.max.y+.2f*H) continue;
                if (box.max.x < middle.x) left = Mathf.Max(left,box.max.x);
                if (box.min.x > middle.x) right = Mathf.Min(right,box.min.x);
            }
            if (right-left > tuning.ShaftWidth*H) return null;
            return p.x + ((left+right)*.5f-middle.x)/H;
        }

        public void Follow(bool snap)
        {
            snap |= reset;
            reset = false;
            float dt = Time.deltaTime;
            if (!snap && dt <= 0) return;
            int room = rooms.Room;
            bool riding = upper?.Riding == true || city?.Lift.Riding == true;
            Vector2 p = rooms.MapPosition;
            if (!snap)
            {
                // 刚体位置用于判定，LateUpdate 用与角色同一帧的插值位置。
                Vector2 delta = ((Vector2)player.transform.position - body.position) / H;
                p += new Vector2(delta.x,-delta.y);
            }
            var speed = riding ? Vector2.zero : body.velocity/H;
            var aim = motion.Aim(p,speed,riding || player.CameraGrounded,player.OnWall,
                player.FromWall,ShaftCenter(p),dt,snap);
            float halfWidth = sceneCamera.orthographicSize * sceneCamera.aspect / H;
            float lead = aim.x-p.x;
            if (lead > 0)
            {
                float weight = Mathf.Clamp01(lead);
                if (p.y < 11.2f) lead += weight*GapLead(p.x, 50f, 54f, 62f);
                else if (room == 7 && p.y < 17.1f) lead += weight*GapLead(p.x, 23f, 26.3f, 33.5f);
            }
            if (upper != null) lead = upper.UpperLead(p, lead, riding);
            float right = rooms.Rock != null ? rightEdge :
                branches ? 198.6f : city != null ? 166 : upper != null ? 118 : 92;
            float x = p.x + lead;
            float y = aim.y;
            if (room == 3 && p.y > 11.5f && p.y < 20)
                y = Mathf.Lerp(y,Mathf.Max(y,p.y+.55f),Mathf.InverseLerp(.3f,4f,-speed.y));
            if (upper != null && (riding || room == 13 && !upper.Cleared || room == 12 && p.x < 107))
                y = upper.UpperCameraY(p,riding);
            else if ((room == 10 && p.x > 110) || (room == 12 && p.x > 111))
                y = Mathf.Max(y,aim.y+tuning.GroundHeight+Mathf.Lerp(-.25f,.52f,Mathf.InverseLerp(0,4,-speed.y)));
            city?.CityView(p, halfWidth, ref x, ref y);
            if (room >= RockRoute.First)
            {
                if (room == DesertRoute.Well && !rooms.Desert.WellOpen)
                    x = Mathf.MoveTowards(p.x,25.5f,Mathf.Max(0,halfWidth-1.5f));
                if (room == RockEast.Chain)
                {
                    x = Mathf.MoveTowards(x, RockEast.Switch.x, Mathf.Max(0, halfWidth - 2.35f));
                    y = Mathf.Min(y,-.85f);
                }
                if (room == RockEast.Approach && p.y < 1.68f)
                {
                    float approach = Mathf.InverseLerp(261,264,p.x) * Mathf.InverseLerp(274,271,p.x);
                    x = Mathf.MoveTowards(x,267.5f,Mathf.Max(0,halfWidth-1.45f)*approach);
                }
                if (room == 29 && p.y < 14)
                {
                    float approach = Mathf.InverseLerp(216,220,p.x) * Mathf.InverseLerp(232,228,p.x);
                    x = Mathf.MoveTowards(x,224.14f,Mathf.Max(0,halfWidth-1.45f)*approach);
                }
            }
            var focus = motion.Follow(aim,new Vector2(x,y),dt,snap,city?.Looking == true);
            Vector3 dest = rooms.Point(Mathf.Clamp(focus.x,halfWidth,right-halfWidth),focus.y);
            dest.z = -15;
            sceneCamera.transform.position = dest;
        }
    }
}
