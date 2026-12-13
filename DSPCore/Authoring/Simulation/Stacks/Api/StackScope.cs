namespace DSPCore;

/// <summary>选择堆叠修饰器生效的容器。 Selects the containers affected by a stack modifier.</summary>
public enum StackScope
{
    /// <summary>作用于背包、箱子和配送栏。 Applies to the inventory, storage boxes, and delivery package.</summary>
    All,
    /// <summary>作用于玩家背包。 Applies to the player inventory.</summary>
    PlayerInventory,
    /// <summary>作用于普通仓储。 Applies to ordinary storage.</summary>
    StorageBox,
    /// <summary>作用于物流配送栏。 Applies to the delivery package.</summary>
    DeliveryPackage
}
