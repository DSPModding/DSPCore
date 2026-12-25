# 复合制造台 / Mixed assembler

在 `Awake` 中向 `Register` 传入已绑定的 `ModContext`。示例克隆制造台 Mk.III，保留组装并增加熔炼和铸造。铸造配方用两块铁在两秒内生产一个齿轮，只能用机器加工。使用时为 `press` 和 `cast-gear` 提供翻译，并按需安排格位和解锁。

Pass the bound `ModContext` to `Register` in `Awake`. The Mk.III clone keeps assembly and adds smelting and casting. Its machine-only casting recipe turns two iron ingots into one gear in two seconds. Provide translations for `press` and `cast-gear`, then choose cells and unlocks as needed.

首次调用 `AssemblerRecipeType` 会替换继承类别，因此要明确写出希望保留的原版类别。用 `GameEnums.CanMachineUseRecipe` 检查机器物品和配方编号。

The first `AssemblerRecipeType` call replaces inherited categories. Include every native category you want to keep. Use `GameEnums.CanMachineUseRecipe` with the machine item and recipe IDs to check the result.
