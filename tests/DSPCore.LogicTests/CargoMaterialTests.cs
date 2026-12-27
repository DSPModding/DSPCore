using System;
using UnityEngine;

namespace DSPCore.LogicTests
{
    internal static partial class Program
    {
        private static void CargoMaterialTests()
        {
            var mod = DspCore.Bind("mod", ModKind.Standard);
            var data = mod.TestPhase();
            var face = new Color(0.1f, 0.2f, 0.3f, 0.4f);
            var side = new Color(0.5f, 0.6f, 0.7f, 0.8f);
            var fixedItem = data.CreateItem(new ProtoStableId("cargo", 11997)).Type(EItemType.Material).StackSize(1).CargoColors(face, side).Proto;

            var builder = data.CreateItem(new ProtoStableId("cargo-builder", 501));
            var registered = CreateRichCargoIconDesc();
            var expectedBuilder = CreateRichCargoIconDesc();
            True(ReferenceEquals(builder, builder.CargoIconDesc(registered)), "builder CargoMaterial returns same builder");
            registered.metallic = 0.999f;
            registered.faceColor = new Color(0.9f, 0.9f, 0.9f, 0.9f);

            var direct = new ItemProto { ID = 502 };
            var expectedDirect = CreateRichCargoIconDesc();
            expectedDirect.prop5 = .19f;
            var directInput = CreateRichCargoIconDesc();
            directInput.prop5 = .19f;
            True(ReferenceEquals(direct, direct.SetCargoIconDesc(directInput)), "extension returns same item");

            directInput.prop5 = .27f;
            var builderLatest = data.CreateItem(new ProtoStableId("cargo-builder-latest", 503));
            True(ReferenceEquals(builderLatest, builderLatest.CargoColors(face, side).CargoIconDesc(CreateRichCargoIconDesc())), "builder latest material wins");

            var directLatest = new ItemProto { ID = 504 };
            True(ReferenceEquals(directLatest, directLatest.SetCargoIconDesc(CreateRichCargoIconDesc()).SetCargoColors(face, side)), "extension latest colors win");

            var builderDefaults = data.CreateItem(new ProtoStableId("cargo-builder-defaults", 505));
            builderDefaults.CargoColors(face, side);

            Reject<ArgumentNullException>(() => new ItemProto().SetCargoIconDesc(null!));
            Reject<ArgumentNullException>(() => ((ItemProto)null!).SetCargoIconDesc(new IconToolNew.IconDesc()));
            Reject<ArgumentNullException>(() => builderDefaults.CargoIconDesc(null!));

            LDB.items.dataArray = [fixedItem, builder.Proto, direct, builderLatest.Proto, directLatest, builderDefaults.Proto];
            var atlas = new IconSet { itemDescArr = new float[320] };
            atlas.itemIconIndex[fixedItem.ID] = 1;
            atlas.itemIconIndex[builder.Id] = 2;
            atlas.itemIconIndex[direct.ID] = 3;
            atlas.itemIconIndex[builderLatest.Id] = 4;
            atlas.itemIconIndex[directLatest.ID] = 5;
            atlas.itemIconIndex[builderDefaults.Id] = 6;
            atlas.itemIconIndex[506] = 7;
            var peer = DspCore.Bind("cargo.peer", ModKind.Standard);
            var peerMaterial = CreateRichCargoIconDesc();
            peerMaterial.sideColor = face;
            peer.RegisterCargoIconDesc(506, peerMaterial);
            peerMaterial.sideColor = side;
            CargoIconColors.Apply(atlas);
            var values = atlas.itemIconDescBuffer.Uploaded!;

            var expectedPeer = CreateRichCargoIconDesc();
            expectedPeer.sideColor = face;
            AssertCargoIconDesc(values, 7, expectedPeer, "peer numeric id snapshots its own material");
            AssertCargoIconDesc(values, 1, CreateExpectedDefault(face, side), "SetCargoColors defaults");
            AssertCargoIconDesc(values, 2, expectedBuilder, "builder full material snapshot");
            AssertCargoIconDesc(values, 3, expectedDirect, "extension full material");
            AssertCargoIconDesc(values, 4, CreateRichCargoIconDesc(), "builder latest material");
            AssertCargoIconDesc(values, 5, CreateExpectedDefault(face, side), "extension latest colors");
            AssertCargoIconDesc(values, 6, CreateExpectedDefault(face, side), "builder CargoColors defaults");
            // A new atlas can assign different slots to the same items.
            atlas.itemDescArr = new float[360];
            atlas.itemIconIndex[506] = 2;
            atlas.itemIconIndex[builder.Id] = 7;
            atlas.itemIconIndex[507] = 8;
            atlas.itemDescArr[0] = .33f;
            atlas.itemDescArr[320] = .42f;
            atlas.itemDescArr[40 + 39] = .73f;
            CargoIconColors.Apply(atlas);
            values = atlas.itemIconDescBuffer.Uploaded!;
            AssertCargoIconDesc(values, 2, expectedPeer, "numeric registration follows the rebuilt atlas");
            AssertCargoIconDesc(values, 7, expectedBuilder, "builder follows the rebuilt atlas");
            Equal(.33f, values[0], "reserved empty icon survives upload");
            Equal(.42f, values[320], "unmodified vanilla icon survives upload");
            Equal(.73f, values[79], "legacy colors preserve unrelated atlas data");
        }

        private static IconToolNew.IconDesc CreateRichCargoIconDesc()
        {
            return new IconToolNew.IconDesc
            {
                name = "ignored-name",
                id = 11997,
                texture = null!,
                faceColor = new Color(0.11f, 0.12f, 0.13f, 0.14f),
                sideColor = new Color(0.21f, 0.22f, 0.23f, 0.24f),
                faceEmission = new Color(0.31f, 0.32f, 0.33f, 0.34f),
                sideEmission = new Color(0.41f, 0.42f, 0.43f, 0.44f),
                iconEmission = new Color(0.51f, 0.52f, 0.53f, 0.54f),
                reserved0 = new Color(0.61f, 0.62f, 0.63f, 0.64f),
                reserved1 = new Color(0.71f, 0.72f, 0.73f, 0.74f),
                metallic = 0.81f,
                smoothness = 0.82f,
                solidAlpha = 0.83f,
                iconAlpha = 0.84f,
                iconVari = 0.85f,
                liquidity = 0.86f,
                prop0 = 0.91f,
                prop1 = 0.92f,
                prop2 = 0.93f,
                prop3 = 0.94f,
                prop4 = 0.95f,
                prop5 = 0.96f,
                commit = true
            };
        }

        private static IconToolNew.IconDesc CreateExpectedDefault(Color face, Color side)
        {
            return new IconToolNew.IconDesc
            {
                faceColor = face,
                sideColor = side,
                faceEmission = new Color(0f, 0f, 0f, 1f),
                sideEmission = new Color(0f, 0f, 0f, 1f),
                iconEmission = new Color(0.2f, 0.2f, 0.2f, 1f),
                reserved0 = new Color(0f, 0f, 0f, 0f),
                reserved1 = new Color(0f, 0f, 0f, 0f),
                metallic = 0.8f,
                smoothness = 0.5f,
                solidAlpha = 1f,
                iconAlpha = 1f
            };
        }

        private static void AssertCargoIconDesc(float[] values, int iconIndex, IconToolNew.IconDesc expected, string message)
        {
            var start = iconIndex * 40;
            AssertCargoColor(values, start, expected.faceColor, message + " face");
            AssertCargoColor(values, start + 4, expected.sideColor, message + " side");
            AssertCargoColor(values, start + 8, expected.faceEmission, message + " face emission");
            AssertCargoColor(values, start + 12, expected.sideEmission, message + " side emission");
            AssertCargoColor(values, start + 16, expected.iconEmission, message + " icon emission");
            AssertCargoColor(values, start + 20, expected.reserved0, message + " reserved0");
            AssertCargoColor(values, start + 24, expected.reserved1, message + " reserved1");
            Equal(expected.metallic, values[start + 28], message + " metallic");
            Equal(expected.smoothness, values[start + 29], message + " smoothness");
            Equal(expected.solidAlpha, values[start + 30], message + " solidAlpha");
            Equal(expected.iconAlpha, values[start + 31], message + " iconAlpha");
            Equal(expected.iconVari, values[start + 32], message + " iconVari");
            Equal(expected.liquidity, values[start + 33], message + " liquidity");
            Equal(expected.prop0, values[start + 34], message + " prop0");
            Equal(expected.prop1, values[start + 35], message + " prop1");
            Equal(expected.prop2, values[start + 36], message + " prop2");
            Equal(expected.prop3, values[start + 37], message + " prop3");
            Equal(expected.prop4, values[start + 38], message + " prop4");
            Equal(expected.prop5, values[start + 39], message + " prop5");
        }

        private static void AssertCargoColor(float[] values, int offset, Color expected, string message)
        {
            for (var i = 0; i < 4; i++)
            {
                Equal(expected[i], values[offset + i], message + "[" + i + "]");
            }
        }
    }
}

public class IconToolNew
{
    [Serializable]
    public class IconDesc
    {
        public string name = "";
        public int id;
        public Texture2D texture = null!;
        public Color faceColor;
        public Color sideColor;
        public Color faceEmission;
        public Color sideEmission;
        public Color iconEmission;
        public Color reserved0;
        public Color reserved1;
        public float metallic;
        public float smoothness;
        public float solidAlpha;
        public float iconAlpha;
        public float iconVari;
        public float liquidity;
        public float prop0;
        public float prop1;
        public float prop2;
        public float prop3;
        public float prop4;
        public float prop5;
        public bool commit;
    }
}
