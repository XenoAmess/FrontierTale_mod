# 开箱自动拾取

适用于《开拓物语》Windows Mono 2.2.2（Steam 构建 27112553，模组 SDK v1）。

打开上锁的野外战利品箱时自动开锁，跳过开锁小游戏、扫灰和逐格揭晓。每次开箱后等待 0.7 秒再拾取第一格，之后每隔 0.35 秒取一格，箱子取空后自动关闭。能合并的物品会按原版规则堆叠。背包放不下剩余物品时，自动拾取停止，箱子保持打开。

在「设置 → 游戏」可以切换「宝箱自动拾取」。默认开启，切换后立即生效，重启游戏也会保留选择。关闭时仍自动开锁和跳过扫灰，物品由玩家手动拾取，取空后也由玩家关箱。

## 安装

在[创意工坊](https://steamcommunity.com/sharedfiles/filedetails/?id=3845840370)订阅，或把 `quick-chest-loot` 复制到游戏的 `FrontierTale_Data/Mods`。在主菜单的模组列表中启用对应副本，然后重启游戏。手动更新时覆盖同一个目录。

## 1.1.1 更新

- 适配 2.2.2 的物品堆叠上限和背包容量接口，修复模组在游戏启动时加载失败的问题。
- 取物时按原版的容量规则补齐已有堆叠，达到可用格数上限时把剩余物品留在箱内。金币直接入账。
- 「宝箱自动拾取」继续通过官方 SDK 挂载到「设置 → 游戏」，沿用更新前的开关选项。重新打开设置时，开关和恢复默认按钮会重新绑定。

## 编译

在仓库根目录执行以下命令，把 `GameDir` 替换为游戏安装目录。编译会更新模组目录里的 `quick-chest-loot/QuickChestLoot.dll`。

```powershell
dotnet build mod_quick_chest_loot/Source/QuickChestLoot.csproj -c Release '-p:GameDir=Z:/SteamLibrary/steamapps/common/FrontierTale'
```

[通用模组开发说明](../docs/modding.md)
