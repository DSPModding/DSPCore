using DSPCore;

namespace ExampleMod;

public static class RecipeTypeRegistrationExample
{
    public static void Register(ModContext mod)
    {
        var casting = mod.RegisterRecipeType("casting");
        mod.CreateProtos(data =>
        {
            data.CloneBuilding("press", 2305)
                .AssemblerRecipeType(ERecipeType.Assemble, ERecipeType.Smelt, casting)
                .BuildBar(4);
            data.CreateRecipe("cast-gear", casting, 2.0, [new(1101, 2)], [new(1201)])
                .Handcraft(false);
        });
    }
}
