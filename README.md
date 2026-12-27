# 谷语 DewWords 1.1.0

**1.1.0 新增** [收藏单词和句子](docs/guide.md#我的收藏)，扩充离线词库，支持在部分[英文 Mod 里查词和对照中文](docs/guide.md#其他-mod-里的英文)。重点适配了 Stardew Valley Expanded（SVE）和 Lookup Anything。

在《星露谷物语》里学英语。和村民聊天时查短语、听英文、对照游戏里的中文。收到任务信、翻日志或查看背包物品时，也能把眼前的英文放进阅读框。第二天回到农舍，还可以用留声机重听昨天常查的词和句子。

**[下载 1.1.0 安装包](https://github.com/lxy20211010/DewWords/releases/download/v1.1.0/DewWords-1.1.0-Mod.zip) · [Nexus Mods](https://www.nexusmods.com/stardewvalley/mods/57575?tab=files) · [最新版本](https://github.com/lxy20211010/DewWords/releases/latest) · [玩家手册与按键表](docs/guide.md) · [安装包内的纯文字说明](src/说明.txt) · [按键速查 PDF](docs/controls.pdf)**

*DewWords helps Chinese speakers learn English through Stardew Valley. Look up words in dialogue, letters, quests and item descriptions, listen to English speech, and revisit yesterday’s lookups and your favorite words and sentences at the farmhouse gramophone. Definitions and translations are in Simplified Chinese.*

安装时请选择文件名以 `-Mod.zip` 结尾的附件。GitHub 自动生成的 Source code 压缩包仅供查看源码。

## 先试一次查词

1. 本版支持 Windows，macOS 仍在测试中。目标环境为 Stardew Valley 1.6.15 和 [SMAPI](https://smapi.io/) 4.5.2。备份存档后，将对应版本安装包里的 `DewWords` 文件夹解压到 `Mods`，用 SMAPI 启动。升级时请先看[保留设置和唱片](docs/guide.md#升级时保留设置和唱片)。
2. 在主标题页按 **F6** 打开练习。按一下 **R3（按下右摇杆）或 Q** 进入查词，用十字键或鼠标选中 `drop off`。送鸡蛋的语境里，这个短语表示「顺路送到」。按 **X** 或左键点词听短语，再按 **Y** 或空格听整页。
3. 再按一次 **R3 或 Q** 退出查词，按 **F6** 关闭练习。完整学习功能推荐使用 **English** 界面。1.1.0 也能在中文界面里查部分 Mod 显示的英文。

**Mac 玩家**　两个系统共用同一个安装包。先按 [SMAPI 的 Mac 指南](https://stardewvalleywiki.com/Modding:Installing_SMAPI_on_Mac) 安装前置，再看[安装和快捷开关](docs/guide.md#安装和快捷开关)。Mac 版尚待实机验证。功能键可能需要同时按住 Fn。

首次安装后，第一次进入英文存档并能自由行动时，左上角会短暂提示查词键和改键位置。按键和其他 Mod 冲突时，到家中留声机打开「设置 → 按键设置」。提示会自动消失，升级保留原有配置。

![练习页选中 drop off 后显示音标、短语释义与小灯泡](docs/lookup.png)

**从旧版升级**　退出游戏，先备份旧文件夹到 Mods 之外，再把新版合并到原文件夹。请保留原来的 `config.json`。从 V0.8.1 起，谷语还会把设置备份到本机，启动时可恢复缺失的配置。昨日唱片继续按存档和角色保存。

## 默认按键

手柄按 Xbox 键名标注。**查词按一下进入，再按一下退出。** 在支持查词的界面，左上角的小木牌会提示按键。

**自由行走时**，如果没有打开对话或菜单，谷语不显示木牌，也不接管查词键。拾取普通物品时，英文名旁仍会自动显示中文。

| 查词时 | 手柄 | 键鼠 |
| --- | --- | --- |
| 进入或退出查词 | R3 | Q |
| 左右选词、上下换行 | 十字键 | 方向键或鼠标悬停 |
| 听词或短语 | X | 左键点词 |
| 听当前英文整页 | Y | 空格 |
| 慢读刚才的词或整页 | LT | Shift + 空格 |
| 看整段中文，再按翻页或收起 | RT | 鼠标右键 |
| 收藏或取消收藏 | A | F 或点星星 |
| 阅读框翻页 | LB 上一页，RB 下一页 | 滚轮向上或向下，也可用 PageUp / PageDown |
| 先收起译文，再退出查词 | B | Esc |

- **对话、皮埃尔的每日求助和 F6 练习**直接在原文上标出词或短语。键鼠也可以直接悬停查词、按 F7 朗读或按 F9 看中文。出现剧情选项时，由游戏处理回答。
- **任务信、日志、背包、宝箱等**会打开阅读框。查物品时先让说明显示出来。物品说明单独放在前面，背包里的农场名、余额、总收入和日期合在一页。
- **商店**按「物品说明」「在售商品」「店主对话」依次分页，没显示的内容会跳过。**特别订单板**左右两张告示各占一页。朗读和翻译只针对当前页。退出查词后再买东西或接任务。
- **习惯旧版按键**也可以继续用 F10 开关查词、F7 读词、Shift + F7 读整页、Ctrl + F7 慢读、F9 翻译。改键后以界面提示为准。
- **F8** 暂停或重新开启谷语。暂停后按游戏原有方式操作。图片中的文字和特殊绘制的菜单可能读不到。译文优先使用本机游戏的官方中文，无法完整匹配时可能显示「逐词参考」或「任务摘要」。

## 农舍的留声机

留声机优先放在能走到的空桌上。没有合适的桌子时会找一块安全的地板，保留原有摆件。家里实在放不下时，清出空间后重新进门即可重试。已领过的留声机可以自由搬动，搬走后不会自动补发。

**联机小屋** 请房主和加入的玩家都安装相同版本。房主的农舍和每位玩家入住的小屋分别检查。已有小屋无需重建，创建好角色后回自己家即可。唱片只保存在各自电脑上。暂不支持同机分屏。

站在旁边面对留声机按 **A**，或右键点它。正常过夜保存后，「昨日唱片」可回放前一天常查的词和句子，各最多三条。F6 练习不计入。

- **收藏词句**　在英文存档中进入查词后，按 A / F 或点星星，收藏画线的词或短语。先按 RT / 右键打开翻译，再收藏就会保存画线词所在的句子。到留声机的「收藏词」「收藏句」里重听。收藏在本机立即保存，过夜后仍保留。[查看收藏说明](docs/guide.md#我的收藏)
- **重听**　用十字键或方向键左右切换常查词、常查句、收藏词和收藏句，上下选择条目。按 A、Enter 或空格播放，LT 或 Shift + 空格慢读。在唱片中按 RT / F 收藏或取消，按 L3 / Z 撤销最近一次取消。
- **手册**按 Y / H 或点右上角的小书打开，空唱片也能看。左右键、LB / RB、PageUp / PageDown 或滚轮翻页，B / Esc 返回。
- **设置**按手柄 X 或键盘 O，可调音量和语速、开关拾取中文和查词提示。隐藏木牌后仍可用快捷键查词。
- **改键**在设置中再按一次 X 或 O，进入[按键设置](docs/guide.md#按键设置)。手柄和键鼠可分别修改查词操作，也可以单独恢复默认。改完逐层返回到唱片保存。

想用 **LT 查词**，可以从默认布局把「查词开关」改为 LT。普通对话和普通宝箱里用 LT 查词、R3 慢读。在背包、信件和商店等菜单里，两键会临时互换，用 R3 查词、LT 慢读。按键设置里，查词和慢读两行都会用绿色标出临时按键。

**朗读时自动降低背景音**　新装默认 150%，最高 200%，升级保留原音量。打开留声机设置，按 A 或回车试听。主语音超过 100% 会进一步增强人声并调低音乐和环境音，结束后平滑恢复。脚步、工具和菜单音效保留原来的音量。

![谷语使用手册的手柄按键页](docs/manual.png)

查词、语音和复习可离线使用。Windows 继续使用 SAPI，Mac 优先用系统英文语音合成，失败时尝试内置的 `say`。备用语音最高按系统输出音量播放。学习记录保存在本机。**留声机随存档保存，卸载或降级前请备份存档，移除该物品并过夜保存。** 详见[摆放、控制台领取、改键与排错](docs/guide.md)。

## 美式音标

选中单词或短语即可查看音标，无需按新键。音标跟随当前词形，例如 quail /kweɪl/、quails /kweɪlz/。遇到没有可靠读音的词，气泡仍可正常查释义和朗读。

## 更新与反馈

启用更新检查后，SMAPI 会在发现新版时提醒你，安装时间由你决定。从 1.0.2 起，谷语同时提供 Nexus Mods 和 GitHub 两个更新来源。请从 [Nexus Mods](https://www.nexusmods.com/stardewvalley/mods/57575) 或 [GitHub 发行页](https://github.com/lxy20211010/DewWords/releases)下载新版，按上面的升级说明安装。早期本地测试版需要手动更新一次。

[提交使用反馈](https://github.com/lxy20211010/DewWords/issues) · [查看按键速查表](docs/controls.pdf)

## 开发与许可

报告问题时请注明游戏和 SMAPI 版本、界面语言、场景、输入设备、按键顺序和实际结果。反馈词义时请附村民名字及英文原句。分享截图或日志前请隐去个人信息。

[开发与验证](开发与验证.md) · [首次发布与后续更新](docs/release.md) · [项目开发规范](AGENTS.md) · [C# 项目](src/DewWords.csproj) · [原版 NPC 对话分析](lexicon/coverage.tsv)

美式音标取自 [CMUdict](https://github.com/cmusphinx/cmudict) 并离线转换，补充了部分语境读音。词典基于 [ECDICT](https://github.com/skywind3000/ECDICT)，字图使用 [Fusion Pixel Font](https://github.com/TakWolf/fusion-pixel-font)。详见[第三方许可](src/licenses)。本项目使用了生成式 AI 协助开发、编写部分 SVE 学习译文和制作说明材料。学习译文未经人工逐句审校，优先使用玩家已安装的匹配汉化。

每个发布版本均使用本地 Git 保存。先完成测试、核对源码和安装包，再以清晰的版本说明提交，并创建与 manifest.json 一致的附注标签（如 `v1.1.0`）。旧标签不移动。V0.1 至 V0.4 由原始源码 ZIP 还原。

使用 .NET 6 引用包和本机游戏库，在此目录运行 `dotnet build src/DewWords.csproj -c Release`。更换游戏路径时可设置 MSBuild 属性 GamePath。不要将游戏或第三方 Mod 的文件提交到此目录。
