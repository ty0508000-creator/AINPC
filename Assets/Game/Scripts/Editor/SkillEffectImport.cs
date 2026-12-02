using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class SkillEffectImport
{
    [Serializable] class Manifest { public int[] pivot; public int[] source_size; public Frame[] frames; }
    [Serializable] class Frame { public Sheet sheet; }
    [Serializable] class Sheet { public int x; public int y; public int width; public int height; }

    public static void Verify()
    {
        Run();
        foreach (string name in new[] { "MoonSlash", "GuardAura", "RecoveryAura" })
        {
            var frames = (Sprite[])typeof(RpgSkillController).GetMethod("LoadEffectFrames",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, new object[] { name });
            int expected = name == "MoonSlash" ? 11 : name == "GuardAura" ? 40 : 16;
            if (frames.Length != expected) throw new Exception(name + " imported frame count " + frames.Length);
        }
        RpgPlayVerification.Run();
    }

    [MenuItem("Tools/AINPC/Import Skill Effects")]
    public static void Run()
    {
        foreach (string name in new[] { "MoonSlash", "GuardAura", "RecoveryAura" })
        {
            string path = "Assets/Resources/Effects/PVFX/" + name;
            AssetDatabase.ImportAsset(path + ".png", ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path + ".png");
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(path + ".json"));
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 2048;
            importer.spritePixelsPerUnit = 32f;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path + ".png");
            var sprites = new SpriteMetaData[manifest.frames.Length];
            for (int i = 0; i < sprites.Length; i++)
            {
                var sheet = manifest.frames[i].sheet;
                sprites[i] = new SpriteMetaData
                {
                    name = name + "_" + i.ToString("D2"),
                    rect = new Rect(sheet.x, texture.height - sheet.y - sheet.height, sheet.width, sheet.height),
                    alignment = (int)SpriteAlignment.Custom,
                    pivot = new Vector2((float)manifest.pivot[0] / manifest.source_size[0],
                        1f - (float)manifest.pivot[1] / manifest.source_size[1])
                };
            }
#pragma warning disable 0618
            importer.spritesheet = sprites;
#pragma warning restore 0618
            importer.SaveAndReimport();
        }
    }
}
