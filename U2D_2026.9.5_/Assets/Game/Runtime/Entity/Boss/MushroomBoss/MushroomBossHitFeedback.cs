using LittleWitch.Game.Entity.Player;
using UnityEngine;
using static LittleWitch.Game.Entity.Boss.MushroomBoss.MushroomBossPresentation;
using static UnityEngine.Object;

namespace LittleWitch.Game.Entity.Boss.MushroomBoss
{
    internal sealed class MushroomBossHitFeedback
    {
        public bool Flashing => flash.enabled;
        float contactAge, flashLife;
        bool downward;
        SpriteRenderer flash;
        Material flashMaterial;
        Transform burst;
        readonly Transform[] sparks = new Transform[16];

        public MushroomBossHitFeedback(Transform transform, SpriteRenderer queen, PlayerComboAnimation melee, Sprite markerSprite)
        {
            flash = new GameObject("Boss hit silhouette").AddComponent<SpriteRenderer>();
            flash.transform.SetParent(queen.transform, false);
            flash.sharedMaterial = flashMaterial = new Material(melee.flashShader);
            flash.sortingLayerID = queen.sortingLayerID;
            flash.sortingOrder = queen.sortingOrder + 1;
            burst = new GameObject("Staff impact").transform;
            burst.SetParent(transform, false);
            for (int i = 0; i < sparks.Length; i++)
            {
                var piece = new GameObject("Spark").AddComponent<SpriteRenderer>();
                sparks[i] = piece.transform;
                sparks[i].SetParent(burst, false);
                piece.sprite = markerSprite;
                piece.sortingOrder = i < 4 ? 14 : 13;
                piece.color = i < 4 ? Cream : i < 10 ? new Color(.81f,.68f,1) : Gold;
            }
        }

        public void Dispose()
        {
            Destroy(flashMaterial);
        }

        public void SyncFlash(SpriteRenderer queen)
        {
            flash.sprite = queen.sprite;
            flash.transform.localScale = new Vector3(queen.flipX ? -1 : 1, 1, 1);
        }

        public void HideFlash() => flash.enabled = false;

        public void ResetContact()
        {
            flash.enabled = false;
            burst.gameObject.SetActive(false);
        }

        public void Contact(bool heavy, Vector3 point)
        {
            contactAge = 0;
            downward = heavy;
            flashLife = heavy ? .08f : .05f;
            burst.position = point;
            burst.gameObject.SetActive(true);
            UpdateContact(0);
        }

        public void UpdateContact(float dt)
        {
            if (!burst.gameObject.activeSelf) return;
            contactAge += dt;
            flash.enabled = contactAge < flashLife;
            if (contactAge >= .16f)
            {
                burst.gameObject.SetActive(false);
                return;
            }
            for (int i = 0; i < sparks.Length; i++)
            {
                bool ray = i < 4, star = i >= 10;
                int index = star ? (i - 10) / 2 : i;
                float angle = ray ? 45 * i + 12 : (star ? 120 * index + 45 : 60 * index + 13);
                var rotation = Quaternion.Euler(0, 0, angle);
                float u = Mathf.Clamp01(contactAge / (ray ? .10f : star ? .16f : .13f));
                var part = sparks[i];
                part.localPosition = ray ? Vector3.zero : rotation * Vector3.right * (.09f + .51f * (2-u)*u);
                part.localRotation = star ? Quaternion.Euler(0, 0, 90 * (i % 2) + u*43) : rotation;
                float length = ray ? (i % 2 == 0 ? .95f : .54f) : star ? .16f : .23f;
                float size = (1-u) * (downward ? 1.26f : 1);
                part.localScale = new Vector3(length * size, (ray ? .052f : .039f) * size, 1);
            }
        }
    }
}
