# XpMultiplier —— 经验倍率模组（Bannerlord Coop）

把英雄技能经验、兵种经验、角色升级速度各自乘一个倍率。服务端权威：倍率只在
服务端算，客户端装同一份只为通过 Coop 的模块校验。参考实现思路见仓库根 `README.md`。

- 版本：1.0.0
- 游戏：Bannerlord v1.4.8 / Bannerlord Coop v0.1.7
- 依赖：无（纯替换 GameModel）

## 安装

服务端和每个客户端都要装，**版本必须完全一致**（否则 Coop 会报
`Server does not support module ...` 或 `Wrong version of module ...`）。

1. 把 `XpMultiplier` 文件夹整个放到：
   - 客户端：`<Steam库>\steamapps\common\Mount & Blade II Bannerlord\Modules\`
   - 专用服务器：`...\DedicatedServer\engine\Modules\`

   装完应该是：

   ```
   Modules\XpMultiplier\SubModule.xml
   Modules\XpMultiplier\bin\Win64_Shipping_Client\XpMultiplier.dll
   Modules\XpMultiplier\bin\Win64_Shipping_Server\XpMultiplier.dll
   Modules\XpMultiplier\ModuleData\xp_config.txt
   ```

   不要多套一层（`Modules\XpMultiplier\XpMultiplier\...` 是错的）。

2. 启动器「模组」页勾选 XpMultiplier，顺序放在 Coop 之后；服务器端确认
   `server-config.json` 的 `modules` 里有 `"XpMultiplier"`。

3. 进存档即生效，不需要新档。

## 调倍率

编辑 `Modules\XpMultiplier\ModuleData\xp_config.txt`：

```
skill_xp    = 3.0    英雄技能经验倍率
troop_xp    = 3.0    兵种经验倍率
level_speed = 3.0    角色升级速度
player_only = false  true = 只加速自己家族，false = 全场生效
```

改完重启游戏（服务端改动要重启服务器）。

## 自检

模块目录下会生成 `xp_multiplier.log`，里面应有 `live models bound: ... =True`。
联机进不去时先看这个日志和 Coop 的模块校验报错。

## 卸载

删掉 `Modules\XpMultiplier`、启动器里取消勾选即可。已获得的经验不会回退。

---

## 开发

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File mods\XpMultiplier\build.ps1
```

产物在 `stage\XpMultiplier\`（已 gitignore）。单目标 `netstandard2.0`：同一份 DLL
同时放进 Client / Server 两个 bin 目录——这个模组只替换 `GameModel`，没有服务端
专属代码，所以不需要 net6.0 分支。

游戏目录默认写死本机路径，换机器可覆盖：

```powershell
dotnet build mods\XpMultiplier\XpMultiplier.csproj -c Release -p:BannerlordRoot="D:\...\Mount & Blade II Bannerlord"
```
