using UnityEngine;

namespace EndlessBattle.Data.ScriptableObjects.Inventory
{
    /// <summary>
    /// Stackable entry Key stored inside the unified Inventory Bag.
    /// Can be earned from Main Rounds and consumed when challenging gated Dungeons.
    /// </summary>
    [CreateAssetMenu(fileName = "Key_Dungeon", menuName = "EndlessBattle/Items/DungeonKey")]
    public class DungeonKeySO : ScriptableObject
    {
        [SerializeField] private string keyId = "key_boss_vault";
        [SerializeField] private string keyName = "Chìa Khóa Hầm Ngục";
        [TextArea(2, 3)]
        [SerializeField] private string description = "Dùng để mở khóa và tiến vào Phụ bản đặc biệt.";
        [SerializeField] private Sprite icon;
        [SerializeField] [Min(1)] private int maxStack = 99;
        [SerializeField] private int sellGoldValue = 25;

        public string KeyId => keyId;
        public string KeyName => keyName;
        public string Description => description;
        public Sprite Icon => icon;
        public int MaxStack => Mathf.Max(1, maxStack);
        public int SellGoldValue => Mathf.Max(1, sellGoldValue);

        public void Configure(string id, string displayName, string desc, Sprite keyIcon, int stackLimit = 99, int sellGold = 25)
        {
            keyId = id;
            keyName = displayName;
            description = desc;
            icon = keyIcon;
            maxStack = Mathf.Max(1, stackLimit);
            sellGoldValue = Mathf.Max(1, sellGold);
        }
    }
}
