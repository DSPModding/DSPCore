using System.IO;
using System.Text;

namespace DSPCore;

public sealed class BlueprintData
{
    public BlueprintBuilding[] buildings = [];
    public int icon0, icon1, icon2, icon3, icon4;
    public void Export(BinaryWriter w) { }
    public void Import(BinaryReader r) { }
    public string ToBase64String() => "";
    public StringBuilder ToBase64StringBuilder() => new();
}

public sealed class BlueprintBuilding
{
    public int index, areaIndex;
    public float localOffset_x, localOffset_y, localOffset_z, localOffset_x2, localOffset_y2, localOffset_z2;
    public float yaw, pitch, tilt, yaw2, pitch2, tilt2;
    public short itemId, modelIndex;
    public int recipeId, filterId;
    public BlueprintBuilding? inputObj, outputObj;
    public int inputFromSlot, inputToSlot, inputOffset, outputFromSlot, outputToSlot, outputOffset;
    public int tempInputObjIdx, tempOutputObjIdx;
    public int[] parameters = [];
    public string? content;
}
