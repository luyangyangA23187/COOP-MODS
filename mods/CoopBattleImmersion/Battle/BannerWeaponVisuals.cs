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
    /// <summary>
    /// 旗帜网格的 tableau 材质处理，对应原 Mod 必需的 BannerFix 环节。
    /// 保留已有 WeaponData 回调，只给名称含 spear_banner 的网格复制材质并写入阵营旗面。
    ///
    /// 引用计数纪律（与 BannerFix 一致）：GetMeshAtIndex / GetMaterial 返回的包装都自带一份原生引用
    /// （NativeObject.Construct 里 IncreaseReferenceCount），只有 ManualInvalidate 会 DecreaseReferenceCount。
    /// 交给引擎建武器实体的那份 data.WeaponMesh 上只要残留额外引用，引擎就拿不走子网格：
    /// 实体会变成「0 个 MetaMesh 组件 + 1 个空布料组件」，旗杆和旗面都不显示。
    /// 所以这里取出的每一个 Mesh / Material 都必须在 finally 里 ManualInvalidate。
    /// </summary>
    internal static class BannerWeaponVisuals
    {
        private static MissionWeapon.OnGetWeaponDataDelegate _original;
        private static readonly MissionWeapon.OnGetWeaponDataDelegate Handler = OnGetWeaponData;

        /// <summary>配置实例（缩放倍数由玩家在管理器里调，不能在代码里写死）。</summary>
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
            // 大小旗都必须先由原生回调完整填充 WeaponData。原生 TableauMaterial 与 WeaponMesh
            // 会被 WeaponEquipped 一起消费；自行拼一套数据会绕过游戏维护的材质缓存和实体状态。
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

            // 旗面图案：RYB 自带的 malfoy_banner_*_material 在武器实体里画不出来（TEX 已确认纹理对象存在，
            // diffuse=ok，所以不是"空纹理"）。这里改用原生 GetTableauMaterial 的同一条路子，
            // 只把样本材质换成原版旗布材质：
            //   样本材质 CreateCopy() → 打开 use_tableau_blending → DiffuseMap2 写本场 banner 的 tableau 纹理。
            // 只要有这条 TableauMaterial，换不换网格都能让旗面显示士兵自己的徽记。
            // 旗布的底纹（金边、织纹这层）来自「样本材质」的 DiffuseMap 贴图，不是 tableau。
            // 大旗的网格是帝国第三档（empire_tier_3_banner），样本也必须用同一件，UV 才对齐、
            // 观感才和原版那面旗一致；小旗仍用 battania 第一档。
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
                    // 与 BannerFix 相同：不管有没有命中 spear_banner 分支，都必须释放这份原生引用。
                    ((NativeObject)mesh).ManualInvalidate();
                }
            }

            // 2026-12-06 03:50：03:25 那版为了把旗面裁到图案包围盒，在 OnGetWeaponData 里对
            // tableau 纹理做 CPU 回读。tableau 纹理是 TableauView 的渲染目标，
            // 回读直接触发原生访问违例（TaleWorlds.Native.dll +0x5245e3，0xc0000005，03:41/03:46 两次），
            // 已整段删除。大旗暂时回到已验证可用的方案：换原版旗网格 + 1.4 倍。
            // 横杆吊旗造型留到下一版，必须用不需要回读 tableau 的做法（例如原版锻造件 spear_banner_* 的网格）。
            if (item.StringId.StartsWith("RYB_malfoy_banner_", StringComparison.Ordinal))
            {
                // 2026-12-06 12:25：物品 XML 的 mesh 已经直接改成原版网格 empire_tier_3_banner
                // （RYB 的 TPAC 与 RuntimeDataCache 已从模组里删掉，见 banner_items.xml），
                // 这里的替换只是兜底：万一 XML 又被改回 malfoy_* 也能画出来。
                // 大旗用小旗以外的网格，是为了让轮廓/比例和小旗区分（用户 02:42 要求）。
                SwapToVanillaFlagMesh(ref data, item.StringId, LargeBannerSampleItemId);
                data.ScaleFactor = LargeBannerScale;
                Log.Info("[banner-visual] LARGE-MESH item=" + item.StringId
                    + " 已换原版旗网格 " + LargeBannerSampleItemId
                    + " 并缩放 scale=" + LargeBannerScale);
            }
            else if (item.StringId.StartsWith("RYB_small_", StringComparison.Ordinal))
            {
                // 小旗和大旗同一个病因：RYB 网格放进武器槽，引擎建出来的是布料组件
                // （01:59 那局 ENTITY: cloths=1、meshes=0；02:13 那局小旗 RYB_small_5r 同样），
                // 布料渲染器画不出 RYB 网格，所以小旗也换原版旗网格。
                // 原版旗杆约 4.3 米，小旗只要背在背上，缩到 0.6 倍。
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

        /// <summary>
        /// 原版旗帜物品：它的旗面材质（battania_tier_1_banner 等）带真实像素，是本环境里唯一
        /// 能确认「纹理会渲染」的样本。只当材质样本用，不显示这面旗。
        /// </summary>
        private const string VanillaSampleItemId = "standard_of_fury_t1";

        /// <summary>
        /// 小旗换成原版旗网格后的整体缩放，来自配置 banner_small_scale（默认 0.6）。
        /// 原版旗杆约 4.3 米，背在背上要缩到步兵尺度。
        /// </summary>
        private static float SmallBannerScale
        {
            get { return _cfg == null ? 0.6f : _cfg.BannerSmallScale; }
        }
        /// <summary>
        /// 大旗专用的原版网格样本：帝国第三档（standard_of_discipline_t3，网格 empire_tier_3_banner）。
        /// 2026-12-06 04:31 用户在 6 面造型展台里选定「从左往右第 3 面」——原版就有这种横杆吊旗轮廓，
        /// 布面从横杆垂下来，远看和小旗（battania 第一档 standard_of_fury_t1）完全不同。
        /// </summary>
        private const string LargeBannerSampleItemId = "standard_of_discipline_t3";

        /// <summary>
        /// 大旗换成原版旗网格后的整体缩放，来自配置 banner_large_scale（默认 1.8）。
        /// 参考：`empire_tier_3_banner` 原高 5.10 米、宽 1.62 米，1.8 倍约 9.2 米高、2.9 米宽
        /// （玩家举着时杆顶接近 10.5 米）。2026-12-06 用户要求尺寸做成配置项，自己调。
        /// </summary>
        private static float LargeBannerScale
        {
            get { return _cfg == null ? 1.8f : _cfg.BannerLargeScale; }
        }

        /// <summary>
        /// 把大旗的武器网格换成原版旗网格（standard_of_fury_t1）。旗面图案不受影响：
        /// 渲染时用的是 WeaponData.TableauMaterial，里面是本场士兵自己的 banner。
        /// 换下来的 RYB 网格是本回调里刚取的独立副本，必须在这里释放，否则会泄漏一份 MetaMesh。
        /// </summary>
        internal static void SwapToVanillaFlagMesh(ref WeaponData data, string itemId)
        {
            SwapToVanillaFlagMesh(ref data, itemId, VanillaSampleItemId);
        }

        /// <summary>
        /// 同上，但可以指定样本物品（大旗专挑另一种文化的第三档网格）。
        /// 指定样本取不到时退回 VanillaSampleItemId，宁可退回也不要留着画不出来的 RYB 网格。
        /// </summary>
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
                    // 物品本来就指向这份原版网格（12:25 之后的正常情况），不用再复制一份 MetaMesh。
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

        /// <summary>
        /// 用原版旗帜材质做样本、本场 banner 做图案，重建一份 tableau 材质。
        /// 与原版 ItemCollectionElementViewExtensions.GetTableauMaterial 的差别只有样本材质来源。
        /// 返回的材质交给 WeaponData.TableauMaterial，不能在这里释放。
        /// </summary>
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

        /// <summary>
        /// 取物品多网格里第一个「不参与 tableau」的子网格材质（原版 GetTableauMaterial 的取样规则）。
        /// 返回的 Material 包装由调用方 ManualInvalidate。
        /// </summary>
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

        /// <summary>
        /// 打印材质上 DiffuseMap / DiffuseMap2 是否有纹理。纹理是判定「resources 描述符 + alpha_test」
        /// 这条根因的最直接证据：diffuse=&lt;null&gt; 就意味着采样 alpha=0、整面旗被裁掉。
        /// </summary>
        private static void DumpMaterialTextures(string tag, string itemId, Material material)
        {
            if (material == null)
            {
                Log.Info("[banner-visual] TEX " + tag + " item=" + itemId + ", material=<null>");
                return;
            }

            // 这里取到的 Texture 包装不再 ManualInvalidate：纹理资源归引擎所有，
            // 诊断只读一次，宁可多留一份包装引用，也不要在渲染线程用纹理前把它释放掉。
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
