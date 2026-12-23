using UnityEngine;
using static LittleWitch.Game.Entity.Boss.MushroomBoss.MushroomBossPresentation;
using static LittleWitch.Game.Entity.Boss.MushroomBoss.MushroomBossBattle;

namespace LittleWitch.Game.Entity.Boss.MushroomBoss
{
    internal sealed class MushroomBossBlockView
    {
        readonly SpriteRenderer forestBody, forestLeftWave, forestRightWave, forestStrike;

        public MushroomBossBlockView(SpriteRenderer body, SpriteRenderer left, SpriteRenderer right, SpriteRenderer strike)
        {
            forestBody = body;
            forestLeftWave = left;
            forestRightWave = right;
            forestStrike = strike;
        }

        static void ShowRegion(SpriteRenderer box, Bounds area)
        {
            box.transform.position = area.center;
            box.transform.localScale = new Vector3(area.size.x, area.size.y, 1);
        }

        public void Draw(MushroomBossChoreography sequence, MushroomBossAttacks attacks, MushroomBossHitFeedback contact)
        {
            var step = sequence.Current;
            float elapsed = sequence.Elapsed;
            bool spin = attacks.SpinActive(sequence);
            ShowRegion(forestBody, sequence.Hurtbox);
            forestBody.color = contact.Flashing ? Cream : step == Step.Dizzy ? Mint :
                (step == Step.WindUp || step == Step.Stomp || step == Step.Combo) ? Gold : new Color32(255, 136, 120, 255);
            forestBody.transform.GetChild(0).localPosition = new Vector3(sequence.Direction * .24f, .21f, 0);
            contact.HideFlash();
            forestStrike.enabled = spin || (step == Step.Dive && elapsed >= MushroomBossAttacks.ImpactTime && elapsed < MushroomBossAttacks.ImpactTime + .11f);
            if (forestStrike.enabled) ShowRegion(forestStrike, spin ? attacks.SpinBox(sequence.X) : attacks.DiveBox);
            forestLeftWave.enabled = forestRightWave.enabled = attacks.WaveActive && !sequence.Ended;
            if (forestLeftWave.enabled)
            {
                ShowRegion(forestLeftWave, attacks.Crest(-1));
                ShowRegion(forestRightWave, attacks.Crest(1));
            }
        }
    }
}
