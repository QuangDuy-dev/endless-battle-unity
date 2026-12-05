#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Visuals;

public static class EnemyPrefabBuilder
{
    public static void BuildPrefab()
    {
        TagManagerHelper.EnsureTagExists("Enemy");

        BuildEnemy(
            "Assets/Prefabs/Characters/Enemies/Enemy_Orc.prefab",
            "Enemy_Orc",
            "Assets/Sprites/Characters/Orc",
            "Orc",
            2.4f,
            new Vector2(1.0f, 1.5f));

        BuildEnemy(
            "Assets/Prefabs/Characters/Enemies/Enemy_Demon.prefab",
            "Enemy_Demon",
            "Assets/Sprites/Characters/Demon",
            "Demon_A",
            2.6f,
            new Vector2(1.1f, 1.5f));

        BuildEnemy(
            "Assets/Prefabs/Characters/Enemies/Boss_BloodMonster.prefab",
            "Boss_BloodMonster",
            "Assets/Sprites/Characters/BloodMonster",
            "Blood Monster_A",
            3.6f,
            new Vector2(1.8f, 2.0f));

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[EnemyPrefabBuilder] Built all Enemy & Boss prefabs successfully.");
    }

    private static void BuildEnemy(
        string prefabPath,
        string goName,
        string spriteDir,
        string filePrefix,
        float scale,
        Vector2 colliderSize)
    {
        var idle = PlayerPrefabBuilder.LoadSprites($"{spriteDir}/{filePrefix}_Idle.png");
        var walk = PlayerPrefabBuilder.LoadSprites($"{spriteDir}/{filePrefix}_Walk.png");
        var attack = PlayerPrefabBuilder.LoadSprites($"{spriteDir}/{filePrefix}_Attack01.png");
        var hurt = PlayerPrefabBuilder.LoadSprites($"{spriteDir}/{filePrefix}_Hurt.png");
        var death = PlayerPrefabBuilder.LoadSprites($"{spriteDir}/{filePrefix}_Death.png");

        PrefabBuilderUtility.CreateOrUpdatePrefab(prefabPath, go =>
        {
            go.name = goName;
            go.tag = "Enemy";
            go.transform.localScale = Vector3.one * scale;

            PlayerPrefabBuilder.CreateContactShadow(go.transform, new Vector3(0f, -0.34f, 0f), new Vector3(0.55f, 0.16f, 1f));

            var visualGo = new GameObject("Visual");
            visualGo.transform.SetParent(go.transform, false);

            var sr = visualGo.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 10;
            sr.flipX = true;
            if (idle != null && idle.Length > 0)
            {
                sr.sprite = idle[0];
            }
            var whiteMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/CharacterSolidWhite.mat");
            if (whiteMat == null)
            {
                whiteMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/SpriteSolidWhite.mat");
            }
            if (whiteMat != null) sr.sharedMaterial = whiteMat;

            var col = go.AddComponent<BoxCollider2D>();
            col.size = colliderSize;

            go.AddComponent<CombatEntity>();

            var anim = go.AddComponent<SpriteSheetAnimator>();
            var so = new SerializedObject(anim);
            PlayerPrefabBuilder.AssignProp(so, "targetRenderer", sr);
            PlayerPrefabBuilder.AssignProp(so, "flipX", true);
            PlayerPrefabBuilder.AssignSpriteArray(so, "idleFrames", idle);
            PlayerPrefabBuilder.AssignSpriteArray(so, "walkFrames", walk);
            PlayerPrefabBuilder.AssignSpriteArray(so, "attackFrames", attack);
            PlayerPrefabBuilder.AssignSpriteArray(so, "hurtFrames", hurt);
            PlayerPrefabBuilder.AssignSpriteArray(so, "deathFrames", death);
            so.ApplyModifiedPropertiesWithoutUndo();
        });
    }
}
#endif
