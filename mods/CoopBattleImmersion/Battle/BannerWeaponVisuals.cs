using System;
using System.Collections.Generic;
using CoopBridge;
using TaleWorlds.Core;
using TaleWorlds.DotNet;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.ObjectSystem;
using TaleWorlds.MountAndBlade.View.Tableaus.Thumbnails;

namespace CoopBattleImmersion
{
    /// <summary>GetMeshAtIndex/GetMaterial 取出的包装持有原生引用；残留会让引擎无法取得子网格，必须在 finally 中 ManualInvalidate。</summary>
    internal static class BannerWeaponVisuals
    {
        private static MissionWeapon.OnGetWeaponDataDelegate _original;
        private static readonly MissionWeapon.OnGetWeaponDataDelegate Handler = OnGetWeaponData;

        private static Config _cfg;

        internal static void Install(Config cfg)
        {
            _cfg = cfg;
            if (MissionWeapon.OnGetWeaponDataHandler == Handler)
            {
                return;
            }

            _original = MissionWeapon.OnGetWeaponDataHandler;
            MissionWeapon.OnGetWeaponDataHandler = Handler;
            Log.Info("[banner] 已接入小旗 tableau 材质处理");
        }

        private static void OnGetWeaponData(ref WeaponData data, MissionWeapon weapon,
            bool isFemale, Banner banner, bool batched)
        {
            // 必须先让原生回调完整填充 WeaponData：TableauMaterial 与 WeaponMesh 会被 WeaponEquipped 一起消费。
            if (_original != null)
            {
                _original.Invoke(ref data, weapon, isFemale, banner, batched);
            }

            ItemObject item = weapon.Item;

            if (!IsModuleBanner(item))
            {
                return;
            }

            MetaMesh weaponMesh = data.WeaponMesh;
            int meshCount = weaponMesh == null ? -1 : weaponMesh.MeshCount;

            DumpVisualData(item, data, banner, batched, meshCount);
            DumpMaterialTextures("ORIG", item.StringId, data.TableauMaterial);

            // 材质样本必须与网格来自同一物品，否则 tableau UV 不对齐；旗布底纹取样本 DiffuseMap。
            string materialSample = item.StringId.StartsWith("RYB_malfoy_banner_", StringComparison.Ordinal)
                ? LargeBannerSampleItemId
                : VanillaSampleItemId;
            Material tableauOverride = null;
            if (banner != null)
            {
                tableauOverride = CreateVanillaTableauMaterial(banner, materialSample);
                if (tableauOverride != null)
                {
                    data.TableauMaterial = tableauOverride;

                    DumpMaterialTextures("OVERRIDE", item.StringId, tableauOverride);
                }
            }

            if (weaponMesh == null)
            {
                return;
            }

            for (int i = 0; i < meshCount; i++)
            {
                Mesh mesh = weaponMesh.GetMeshAtIndex(i);
                if (mesh == null)
                {
                    continue;
                }

                try
                {
                    string name = mesh.Name;
                    if (item.StringId.StartsWith("RYB_small_", StringComparison.Ordinal))
                    {
                        ApplySmallBannerMaterials(mesh, name, banner);
                    }

                    DumpMesh(item, weaponMesh, mesh, i, name);
                }
                catch (Exception e)
                {
                    Log.Error("[banner-visual] 网格处理失败: " + item.StringId + ", index=" + i, e);
                }
                finally
                {
                    ((NativeObject)mesh).ManualInvalidate();
                }
            }

            // 不要在 OnGetWeaponData 里 CPU 回读 tableau 纹理：它是 TableauView 的渲染目标，回读会触发原生访问违例。
            if (item.StringId.StartsWith("RYB_malfoy_banner_", StringComparison.Ordinal))
            {
                SwapToVanillaFlagMesh(ref data, item.StringId, LargeBannerSampleItemId);
                data.ScaleFactor = LargeBannerScale;
                Log.Info("[banner-visual] LARGE-MESH item=" + item.StringId
                    + " 已换原版旗网格 " + LargeBannerSampleItemId
                    + " 并缩放 scale=" + LargeBannerScale);
            }
            else if (item.StringId.StartsWith("RYB_small_", StringComparison.Ordinal))
            {
                // RYB 网格放进武器槽只建出布料组件（cloths=1、meshes=0），画不出来，所以小旗也换原版旗网格。
                SwapToVanillaFlagMesh(ref data, item.StringId);
                data.ScaleFactor = SmallBannerScale;
                Log.Info("[banner-visual] SMALL-MESH item=" + item.StringId
                    + " 已换原版旗网格并缩放 scale=" + SmallBannerScale);
            }
        }

        private static bool IsModuleBanner(ItemObject item)
        {
            if (item == null || item.StringId == null)
            {
                return false;
            }
            return item.StringId.StartsWith("RYB_small_", StringComparison.Ordinal)
                || item.StringId.StartsWith("RYB_malfoy_banner_", StringComparison.Ordinal);
        }

        private static void ApplySmallBannerMaterials(Mesh mesh, string name, Banner banner)
        {
            if (name == null || name.IndexOf("spear_banner", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return;
            }

            Material material = mesh.GetMaterial();
            if (material == null)
            {
                return;
            }

            try
            {
                if (banner == null)
                {
                    return;
                }

                // 复制材质写回网格；copy 由网格接管，不能释放。
                Material copy = material.CreateCopy();
                uint flag = (uint)copy.GetShader().GetMaterialShaderFlagMask("use_tableau_blending", true);
                mesh.SetMaterial(copy);
                BannerDebugInfo debugInfo = BannerDebugInfo.CreateManual("CoopBattleImmersion");
                BannerVisualExtensions.GetTableauTextureSmall(banner, in debugInfo, delegate(Texture texture)
                {
                    copy.SetShaderFlags(copy.GetShaderFlags() | flag);
                    copy.SetTexture(Material.MBTextureType.DiffuseMap2, texture);
                });
            }
            finally
            {
                ((NativeObject)material).ManualInvalidate();
            }
        }

        private const string VanillaSampleItemId = "standard_of_fury_t1";

        private static float SmallBannerScale
        {
            get { return _cfg == null ? 0.6f : _cfg.BannerSmallScale; }
        }
        private const string LargeBannerSampleItemId = "standard_of_discipline_t3";

        private static float LargeBannerScale
        {
            get { return _cfg == null ? 1.8f : _cfg.BannerLargeScale; }
        }

        /// <summary>RYB 副本由本回调取得，换网格后必须 ManualInvalidate；TableauMaterial 不受换网格影响。</summary>
        internal static void SwapToVanillaFlagMesh(ref WeaponData data, string itemId)
        {
            SwapToVanillaFlagMesh(ref data, itemId, VanillaSampleItemId);
        }

        /// <summary>指定样本取不到时必须退回 VanillaSampleItemId，不能保留不可渲染的 RYB 网格。</summary>
        private static void SwapToVanillaFlagMesh(ref WeaponData data, string itemId, string sampleItemId)
        {
            try
            {
                MBObjectManager manager = MBObjectManager.Instance;
                ItemObject vanilla = manager == null ? null : manager.GetObject<ItemObject>(sampleItemId);
                ItemObject sourceItem = manager == null ? null : manager.GetObject<ItemObject>(itemId);
                if (sourceItem != null && vanilla != null
                    && string.Equals(sourceItem.MultiMeshName, vanilla.MultiMeshName, StringComparison.Ordinal))
                {
                    Log.Info("[banner-visual] MESH-SAME item=" + itemId + " 网格已是原版 "
                        + sampleItemId + "，跳过复制");
                    return;
                }

                MetaMesh mesh = vanilla == null ? null : vanilla.GetMultiMesh(false, false, false);
                if ((mesh == null || mesh.MeshCount <= 0) && !string.Equals(sampleItemId, VanillaSampleItemId, StringComparison.Ordinal))
                {
                    vanilla = manager == null ? null : manager.GetObject<ItemObject>(VanillaSampleItemId);
                    mesh = vanilla == null ? null : vanilla.GetMultiMesh(false, false, false);
                    if (mesh != null && mesh.MeshCount > 0)
                    {
                        sampleItemId = VanillaSampleItemId;
                    }
                }

                if (mesh == null || mesh.MeshCount <= 0)
                {
                    Log.Warn("[banner-visual] MESH-FALLBACK 原版旗网格不可用，保留 RYB 网格: " + itemId);
                    return;
                }

                MetaMesh replaced = data.WeaponMesh;
                data.WeaponMesh = mesh;
                Log.Info("[banner-visual] MESH-FALLBACK item=" + itemId
                    + " 改用原版旗网格 " + sampleItemId + "，meshCount=" + mesh.MeshCount);
                if (replaced != null)
                {
                    ((NativeObject)replaced).ManualInvalidate();
                }
            }
            catch (Exception e)
            {
                Log.Error("[banner-visual] MESH-FALLBACK 失败: " + itemId, e);
            }
        }

        /// <summary>返回材质交 WeaponData.TableauMaterial 接管，调用方不得释放。</summary>
        private static Material CreateVanillaTableauMaterial(Banner banner, string sampleItemId)
        {
            try
            {
                MBObjectManager manager = MBObjectManager.Instance;
                ItemObject sampleItem = manager == null ? null : manager.GetObject<ItemObject>(sampleItemId);
                if (sampleItem == null && !string.Equals(sampleItemId, VanillaSampleItemId, StringComparison.Ordinal))
                {
                    sampleItemId = VanillaSampleItemId;
                    sampleItem = manager == null ? null : manager.GetObject<ItemObject>(sampleItemId);
                }
                if (sampleItem == null)
                {
                    Log.Warn("[banner-visual] 找不到原版旗帜样本物品: " + sampleItemId);
                    return null;
                }

                Material sample = TakeSampleMaterial(sampleItem);
                if (sample == null)
                {
                    Log.Warn("[banner-visual] 原版旗帜样本没有可用材质: " + sampleItemId);
                    return null;
                }

                try
                {
                    Material tableau = sample.CreateCopy();
                    uint flag = (uint)tableau.GetShader().GetMaterialShaderFlagMask("use_tableau_blending", true);
                    BannerDebugInfo debugInfo = BannerDebugInfo.CreateManual("CoopBattleImmersion");
                    BannerVisualExtensions.GetTableauTextureSmall(banner, in debugInfo, delegate(Texture texture)
                    {
                        tableau.SetShaderFlags(tableau.GetShaderFlags() | flag);
                        tableau.SetTexture(Material.MBTextureType.DiffuseMap2, texture);
                    });
                    return tableau;
                }
                finally
                {
                    ((NativeObject)sample).ManualInvalidate();
                }
            }
            catch (Exception e)
            {
                Log.Error("[banner-visual] 重建 tableau 材质失败", e);
                return null;
            }
        }

        /// <summary>取多网格里第一个不参与 tableau 的子网格材质（原版取样规则）；返回的包装由调用方 ManualInvalidate。</summary>
        private static Material TakeSampleMaterial(ItemObject item)
        {
            MetaMesh multiMesh = item.GetMultiMeshCopy();
            if (multiMesh == null)
            {
                return null;
            }

            Material sample = null;
            try
            {
                int count = multiMesh.MeshCount;
                for (int i = 0; i < count; i++)
                {
                    Mesh mesh = multiMesh.GetMeshAtIndex(i);
                    if (mesh == null)
                    {
                        continue;
                    }

                    try
                    {
                        if (mesh.HasTag("dont_use_tableau"))
                        {
                            continue;
                        }

                        sample = mesh.GetMaterial();
                        break;
                    }
                    finally
                    {
                        ((NativeObject)mesh).ManualInvalidate();
                    }
                }

                if (sample == null && count > 0)
                {
                    Mesh mesh = multiMesh.GetMeshAtIndex(0);
                    if (mesh != null)
                    {
                        try
                        {
                            sample = mesh.GetMaterial();
                        }
                        finally
                        {
                            ((NativeObject)mesh).ManualInvalidate();
                        }
                    }
                }
            }
            finally
            {
                ((NativeObject)multiMesh).ManualInvalidate();
            }

            return sample;
        }

        /// <summary>DiffuseMap 为 null 会采样 alpha=0，整面旗被裁掉。</summary>
        private static void DumpMaterialTextures(string tag, string itemId, Material material)
        {
            if (material == null)
            {
                Log.Info("[banner-visual] TEX " + tag + " item=" + itemId + ", material=<null>");
                return;
            }

            // 取到的 Texture 包装不 ManualInvalidate：纹理归引擎所有，释放会在渲染线程用它之前把它销毁。
            Texture diffuse;
            Texture diffuse2;
            try
            {
                diffuse = material.GetTexture(Material.MBTextureType.DiffuseMap);
                diffuse2 = material.GetTexture(Material.MBTextureType.DiffuseMap2);
            }
            catch (Exception e)
            {
                Log.Error("[banner-visual] 读取材质纹理失败: " + itemId, e);
                return;
            }

            Log.Info("[banner-visual] TEX " + tag + " item=" + itemId
                + ", material=" + material.Name
                + ", diffuse=" + (diffuse == null ? "<null>" : "ok")
                + ", diffuse2=" + (diffuse2 == null ? "<null>" : "ok"));
        }

        private static void DumpVisualData(ItemObject item, WeaponData data, Banner banner, bool batched, int meshCount)
        {
            try
            {
                MetaMesh multiMesh = data.WeaponMesh;
                Log.Info("[banner-visual] DATA item=" + item.StringId
                    + ", meshName=" + item.MultiMeshName
                    + ", usingTableau=" + item.IsUsingTableau
                    + ", banner=" + (banner != null)
                    + ", batched=" + batched
                    + ", meshes=" + meshCount
                    + ", cloth=" + (multiMesh != null && multiMesh.HasClothData())
                    + ", lods=" + (multiMesh != null && multiMesh.HasAnyLods())
                    + ", genLods=" + (multiMesh != null && multiMesh.HasAnyGeneratedLods())
                    + ", tableau=" + (data.TableauMaterial == null ? "<null>" : data.TableauMaterial.Name));
            }
            catch (Exception e)
            {
                Log.Error("[banner-visual] 网格诊断失败: " + item.StringId, e);
            }
        }

        private static readonly string[] ProbeTags =
        {
            "uses_cloth_simulation", "force_enable_cloth", "keep_state", "small_flag", "large_flag",
            "dont_use_tableau"
        };

        private static string DescribeTags(Mesh mesh)
        {
            string result = string.Empty;
            for (int i = 0; i < ProbeTags.Length; i++)
            {
                if (!mesh.HasTag(ProbeTags[i]))
                {
                    continue;
                }

                result = result.Length == 0 ? ProbeTags[i] : result + "+" + ProbeTags[i];
            }

            return result.Length == 0 ? "-" : result;
        }

        private static void DumpMesh(ItemObject item, MetaMesh weaponMesh, Mesh mesh, int index, string name)
        {
            Material material = mesh.GetMaterial();
            try
            {
                Log.Info("[banner-visual] MESH item=" + item.StringId
                    + ", index=" + index
                    + ", name=" + name
                    + ", lod=" + weaponMesh.GetLodMaskForMeshAtIndex(index)
                    + ", noTableau=" + mesh.HasTag("dont_use_tableau")
                    + ", hasCloth=" + mesh.HasCloth()
                    + ", faces=" + mesh.GetFaceCount()
                    + ", tags=" + DescribeTags(mesh)
                    + ", material=" + (material == null ? "<null>" : material.Name));
                DumpMaterialTextures("SUBMESH" + index, item.StringId, material);
            }
            finally
            {
                if (material != null)
                {
                    ((NativeObject)material).ManualInvalidate();
                }
            }
        }
    }
}
