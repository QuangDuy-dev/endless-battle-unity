using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Core.Enums;
using EndlessBattle.Core.Events;
using EndlessBattle.Visuals;

namespace EndlessBattle.UI.Floating
{
    public class DamageTextSpawner : MonoBehaviour
    {
        [SerializeField] private PixelFxFloatingNumber pixelFxPrefab;
        [SerializeField] private FloatingDamageText textPrefab;
        [SerializeField] private int initialPoolSize = 24;

        private struct ActiveSpawnStamp
        {
            public Vector3 Position;
            public float ExpireTime;
        }

        private readonly List<PixelFxFloatingNumber> fxPool = new List<PixelFxFloatingNumber>();
        private readonly List<FloatingDamageText> textPool = new List<FloatingDamageText>();
        private readonly List<ActiveSpawnStamp> recentSpawns = new List<ActiveSpawnStamp>(16);

        private void Awake()
        {
            if (pixelFxPrefab != null)
            {
                for (int i = 0; i < initialPoolSize; i++)
                {
                    var inst = Instantiate(pixelFxPrefab, transform);
                    inst.gameObject.SetActive(false);
                    fxPool.Add(inst);
                }
            }
            else if (textPrefab != null)
            {
                for (int i = 0; i < initialPoolSize; i++)
                {
                    var instance = Instantiate(textPrefab, transform);
                    instance.gameObject.SetActive(false);
                    textPool.Add(instance);
                }
            }
        }

        private void OnEnable()
        {
            CombatEventBus.DamageDealt += OnDamageDealt;
        }

        private void OnDisable()
        {
            CombatEventBus.DamageDealt -= OnDamageDealt;
        }

        private void OnDamageDealt(DamageContext context)
        {
            if (context.Target is not Component targetComp) return;

            Vector3 anchorPos = targetComp is CombatEntity ce
                ? ce.GetHeadPosition() + Vector3.up * 0.35f
                : targetComp.transform.position + Vector3.up * 1.4f;
            Vector3 spawnPos = ResolveNonOverlappingPos(anchorPos);
            Color textColor;
            string displayStr;
            int dmgInt = Mathf.RoundToInt(context.FinalDamage);

            if (context.DamageType == DamageType.TrueDamage)
            {
                textColor = PixelFxPaletteMapper.TrueDamageColor;
                displayStr = $"-{dmgInt}!";
            }
            else if (context.IsCrit)
            {
                textColor = new Color(1.0f, 0.84f, 0.0f);
                displayStr = $"CRIT {dmgInt}!";
            }
            else if (context.ElementalType != ElementalType.None)
            {
                textColor = PixelFxPaletteMapper.GetElementColor(context.ElementalType);
                displayStr = $"-{dmgInt}";
            }
            else
            {
                textColor = context.DamageType == DamageType.Magic
                    ? new Color(0.45f, 0.78f, 1.0f)
                    : Color.white;
                displayStr = $"-{dmgInt}";
            }

            Spawn(displayStr, textColor, spawnPos, context.IsCrit);
        }

        private Vector3 ResolveNonOverlappingPos(Vector3 desired)
        {
            float now = Time.unscaledTime;
            for (int i = recentSpawns.Count - 1; i >= 0; i--)
            {
                if (recentSpawns[i].ExpireTime <= now)
                {
                    recentSpawns.RemoveAt(i);
                }
            }

            Vector3 pos = desired;
            int stackStep = 0;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                bool collides = false;
                for (int i = 0; i < recentSpawns.Count; i++)
                {
                    Vector3 other = recentSpawns[i].Position;
                    if (Mathf.Abs(pos.x - other.x) < 0.92f && Mathf.Abs(pos.y - other.y) < 0.46f)
                    {
                        collides = true;
                        break;
                    }
                }
                if (!collides) break;

                stackStep++;
                float xNudge = (stackStep % 2 == 1 ? 1f : -1f) * 0.22f;
                pos = new Vector3(desired.x + xNudge, desired.y + stackStep * 0.50f, desired.z);
            }

            recentSpawns.Add(new ActiveSpawnStamp { Position = pos, ExpireTime = now + 0.42f });
            return pos;
        }

        public void Spawn(string text, Color color, Vector3 pos, bool isCrit = false)
        {
            if (pixelFxPrefab != null)
            {
                PixelFxFloatingNumber availableFx = null;
                for (int i = 0; i < fxPool.Count; i++)
                {
                    if (!fxPool[i].gameObject.activeSelf)
                    {
                        availableFx = fxPool[i];
                        break;
                    }
                }
                if (availableFx == null)
                {
                    availableFx = Instantiate(pixelFxPrefab, transform);
                    fxPool.Add(availableFx);
                }
                availableFx.Initialize(text, color, pos, isCrit);
                return;
            }

            FloatingDamageText available = null;
            for (int i = 0; i < textPool.Count; i++)
            {
                if (!textPool[i].gameObject.activeSelf)
                {
                    available = textPool[i];
                    break;
                }
            }

            if (available == null && textPrefab != null)
            {
                available = Instantiate(textPrefab, transform);
                textPool.Add(available);
            }

            if (available != null)
            {
                available.Initialize(text, color, pos);
            }
        }
    }
}
