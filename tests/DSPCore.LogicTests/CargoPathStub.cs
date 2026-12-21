public sealed class CargoPath
{
    public byte[] buffer = new byte[10];
    public int pathLength => buffer.Length;
    public readonly CargoContainer cargoContainer = new();

    public bool TryInsertItemAtHead(int itemId, byte stack, byte inc)
    {
        if (buffer[0] != 0) return false;
        new byte[] { 246, 247, 248, 249, 250, 2, 1, 1, 1, 255 }.CopyTo(buffer, 0);
        cargoContainer.cargoPool[1] = (itemId, stack, inc);
        return true;
    }

    public int TryPickItem(int center, int length, int filter, out byte stack, out byte inc)
    {
        if (center != 4 || length != 1) throw new System.InvalidOperationException();
        var cargo = cargoContainer.cargoPool[1];
        stack = cargo.stack;
        inc = cargo.inc;
        System.Array.Clear(buffer);
        return cargo.item;
    }
}

public sealed class CargoContainer
{
    public readonly (int item, byte stack, byte inc)[] cargoPool = new (int, byte, byte)[2];
}
