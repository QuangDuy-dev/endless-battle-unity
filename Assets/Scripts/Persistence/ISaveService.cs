using EndlessBattle.Data.Save;

namespace EndlessBattle.Persistence
{
    public interface ISaveService
    {
        bool Save(int slotIndex, SaveDataDTO data);
        SaveDataDTO Load(int slotIndex);
        bool HasSave(int slotIndex);
        bool DeleteSave(int slotIndex);
        string GetSaveFilePath(int slotIndex);
    }
}
