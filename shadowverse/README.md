# SpireAdvisor · 影之诗双职业离线版 1.6.0

一个面板支持妖精和巫师的单人对局。进入对局时识别主战者所属职业，按需加载对应模型。退出对局或切换职业会清空上局推荐并停止自动操作。其他职业和多人模式不会启动顾问。

## 安装

1. 本次验证使用 STS2 v0.115.0、shadowversebydmod 1.7.1、STS2-RitsuLib 0.6.23 和 MinionLib 0.7.1。
2. 退出游戏，把 `dist/SpireAdvisorForestcraft.zip` 解压到游戏的 `mods` 目录。升级旧版时保留原来的文件夹名，覆盖同名文件。确认新版加载成功后，可把旧的 `runecraft-v35.safetensors` 移到备份目录。检查 `mods/SpireAdvisorForestcraft/` 下直接包含同名 DLL 和 JSON、三份模型、`models.json` 以及三份许可。
3. 在模组列表启用 **SpireAdvisor · Shadowverse**。请停用原版 SpireAdvisor，避免两个面板同时响应热键。原有模组 ID 和显示设置保持不变。

## 操作

| 按键 | 功能 |
| --- | --- |
| F6 | 切换游戏界面高亮。金框标首选，红框标目标。 |
| F7 | 切换详情。Δ 表示与首选相比的对数概率差。 |
| F8 | 显示或隐藏顾问。隐藏时停止自动打。 |
| F9 | 执行当前首选一次。自动打期间按下会先停止自动打。 |
| F10 | 开始或停止当前对局的自动打。每局默认关闭。 |
| F11 / 齿轮 | 调整速度、推荐数量和妖精顶栏通关率。打开时停止自动打。 |

- 面板可以拖动、折叠。也可以点击单步、自动和高亮按钮。速度、显示和位置设置由游戏的 `ModStorage` 存储。
- 面板里的概率表示模型在当前候选之间的选择分布。妖精按训练时的规则合并等价动作，保留不同敌人、来源状态和能力行动者的区别。巫师逐项排名，即使有多张相同的牌也保留各自的概率。
- F9 和 F10 会改变当前对局，游戏照常结算与保存。自动打会在确认弹窗、未识别的界面、操作失败、长时间无进展或反复循环等情况下停下。处理提示后可再按 F10。切出游戏窗口、打开设置或隐藏面板也会停止自动打。没有自动重开。
- 进化和超进化通过影之诗自己的进化点校验与排队入口提交。融合、护符、右键遗物、药水与随从能力走各自的游戏入口。需要二次选牌时，顾问等待新界面后重新评分。


## 妖精的预估通关率

- 顾问在战斗外出现多个可选行动时更新整局通关概率，例如选路线、选牌、事件和商店。战斗、过场和只有一个选项时沿用上次结果，并标注「上次」。本局还没有预测时不显示数字。换职业或退出对局后清空。
- 展开面板、折叠面板和游戏顶栏显示同一结果。在 F11 设置中可独立关闭顶栏显示，F8 隐藏整个顾问。巫师没有对应的预测权重，保留原有推荐。
- 这个数字估计本局最终获胜的概率。训练按游戏的终局胜负计分。打完四个常规首领后，如果进入别西卜战再战败，整局仍算失败。专项评测另行统计击败别西卜的比例。模型训练使用进阶 10、原生 80 张牌池和影之诗首领的妖精训练局，按整局等权，只监督战斗外的多选决策。玩家自己的打法、牌池、进阶和路线会影响准确性。尚未针对玩家对局单独校准。
- 出牌策略和通关预测各用自己的权重。通关预测仅读取公开信息，使用学习端的编码器、决策类型和整局模式嵌入，经 LayerNorm、256 → 64 → 1、GELU 和 sigmoid 得出概率。它不参与动作排名、F9 或 F10 的选择。缺少预测文件或校验失败时仍可使用出牌策略。

## 模型选择与更新

| 职业 | 后端 | 默认文件 | 选择方式 |
| --- | --- | --- | --- |
| 妖精及同职业主战者 | AlphaDefect 修改版 C40，emaR64250，v261685 | `forestcraft-r3.safetensors` | 合并等价动作概率后取最大。自动领金币和指定遗物，宝箱仍可献祭时保留跳过选项 |
| 妖精通关预测 | R59 学习端 v261690 | `forestcraft-clear.safetensors` | 独立计算整局通关率 |
| 巫师及同职业主战者 | SpireNet 修改版 RunePolicy v36，训练版本 8280 | `runecraft-v36.safetensors` | 按原始 logits 取最大，完全相同的分数取靠前者，保留全部合法奖励选项 |

- 两套模型使用各自的词表和观测规则。妖精使用 7,519 项词表和格式 30，增加进化及超进化规则、费用与减费、连击和奥义计数、伤害与格挡预览、事件效果、选牌用途及永久超进化预览。巫师使用 7,066 项词表、别名、每动作 17 列先验及交互量、189 列机制表（计算时补到 192），包括法术增幅、土之秘术、进化和融合预览。
- 妖精 C40 沿用 C38 的词表和 3,175 列静态内容输入。附魔时在副本上比较费用、伤害、格挡和重放等变化。删牌和变换有各自的用途标记。
- C40 增加了「王之奉匣」的印记进度。战斗中满足收集条件时，顾问读取本回合的命中次数、消耗能量和本场战斗施加的负面效果次数。三枚印记的目标分别为 8、5、6。已点亮的印记保留点亮状态，进度不再参与评分。巫师继续沿用 v36 的独立输入。
- 顾问使用玩家自己的牌池、进阶、解锁和分支设置。进阶 10 的妖精在别西卜路线遇到「第零页的裂隙」时，按评测规则将「触碰空白扉页」排除在推荐之外。巫师沿用 v36 的事件选项。训练端固定的开局条件只在无头测试中使用。
- 巫师 v36 会将事件中的升级和附魔预览纳入评分，已超进化或只增加附魔时会按训练端规则修正升级评分，不改变选牌数量、取消条件或卡牌本身。巫师训练宿主为 v0.114.0，验证使用进阶 10、四体系（`spellboost`, `condemned`, `eld_crystal`, `mysterian`）、影之诗 Boss 和别西卜支线。顾问保留玩家自己的牌池、难度和路线。游戏版本、牌池和规则变化可能影响建议质量。
- `models.json` 中的 `alphadefect-r3`、`forestcraft-clear` 和 `spirenet-v36` 各指定一个数据文件及 SHA-256。要替换同一架构、同一特征版本的权重，先离线转换，再更新对应项的 `file` 和 `sha256`，重启游戏即可。使用相对模组目录的文件名，如 `models/runecraft-v36.safetensors`。哈希用于检测文件和清单不一致，请从可信来源一起获取。转换前的 PyTorch 检查点和其他架构的模型无法直接使用。
- 只加载当前职业需要的文件。为兼容安装目录，妖精策略保留了旧的文件名和清单键，加载时会验证 C40 特征版本。策略文件损坏、张量形状或词表不匹配时会停止给出该职业的建议。新增架构需要实现 `IModelBackend`，注册职业与观测配置，加入相应的导出和对拍测试。
- 运行时通过 `ModStorage` 读取本模组随附数据。主线程采集公开信息并检查目标对象，后台仅接收数值副本。推理在进程内用托管 C# 在 CPU 上完成。无需安装 Python、额外推理服务或原生库。`Tests` 和 `tools` 下的开发工具不随模组分发。[工坊规则](https://megacrit.com/sts2-mod-rules/)的本地检查不能替代官方审核。

## 构建与验证

保留上游 SpireAdvisor 项目。`shadowverse/SpireAdvisorForestcraft.csproj` 单独编译需要的扫描器、操作、HUD 和策略。保留原来的 `FORESTCRAFT` 编译符号以隔离原版网络服务。参考代码许可见 [AlphaDefect](Observation/LICENSE.AlphaDefect.txt) 和 [SpireNet](Observation/LICENSE.SpireNet.txt)。

### 妖精 C40 离线转换

已有三份 safetensors 时可直接构建。重新导出需要 Python 3.11+、NumPy、PyTorch 和相应的参考工程。下面的 `$r3` 指向独立的 C40 评测目录。准备方式如下。

1. 以训练目录下 `fleet19/runtime/beelzebub/C40/release/base/base34.tgz` 中的 `game-v0.114.0` 为根目录。保留 `python/sts2rl/content.py`、`enchant_effects.json`、`engine/catalog/vocab.txt` 和 `engine/catalog/v0.115.0/catalog.json`。包名中的 34 是评测框架版本。
2. 按 `R59/eval34.json` 使用评测版 `model-eval34.py` 和 `downfall-eval34.py`，分别放到 `python/sts2rl/model.py` 和 `python/sts2rl/downfall.py`，将评测用的 `forestcraft_downfall_config.json` 放到根目录。C40 观测修订号为 `a6c03f04af8ed84218730258c0f10d844c9b0e069175975b31f467773a7fbae1`。整局回放使用 `runner-3cceb1e17d46d026/source/Sts2Headless` 对应的引擎源码。
3. 策略输入使用候选目录的 `frozen.pt` 及同目录的 `freeze.json`。通关预测输入使用带 `run_auxiliary.clear` 的 R59 学习端完整存档，保留该存档自身的公开信息编码器。策略和预测使用各自的版本号。候选目录仅含已冻结的策略与价值网络，未包含通关预测分支。

~~~powershell
$run = Join-Path $HOME 'workspace/AlphaDefect-Public/game-v0.114.0/python/runs/forestcraft_colab/performance_5000/downfall-rotation-115-20261213'
$r3 = './c40'
$policy = Join-Path $run 'candidates/emaR64250/frozen.pt'
$learner = './learner.pt'
python -B shadowverse/tools/export_r3.py $policy --r3-root $r3
python -B shadowverse/tools/export_r3.py $learner --clear --r3-root $r3
~~~

输出为 FP32 数据文件。策略额外保留内容投影的最后 18 列，战斗外评分层用双精度累加后转回单精度。保留必要的嵌入和公开特征，预计算静态内容投影，压缩重复规则行。优化器、隐藏信息分支和下一手牌预测均不随包分发。模型和构建产物由 Git 忽略。

### 巫师 v36 离线转换与对拍

在仓库根目录执行。`$rune` 为包含 runecraft、py/spire 和 host/out/rune-current 的训练仓库。转换时按原始策略严格载入 `state["model"]`，剔除优化器和仅供训练的输出，保留推理用 FP32 张量及静态特征。生成测试帧还需 v36 的 rune-grades、rune-channel、rune-burnite 和 C++17 编译器，Windows 使用 MinGW g++。原生先验只用于生成 Python 基准帧，游戏里用 C# 实现。

~~~powershell
$ckpt = Join-Path $rune 'host/out/rune-windows/v8280/latest.pt'
python -B shadowverse/tools/export_v36.py $ckpt --root $rune
$frames = 'shadowverse/Tests/work/rune'
python -B shadowverse/tools/reference_v36.py --checkpoint $ckpt --root $rune --out $frames --games 10
$inputs = (Get-ChildItem -LiteralPath $frames -Filter 'rune*.bin').FullName
dotnet run --project shadowverse/Tests/Parity -c Release -- rune models/runecraft-v36.safetensors @inputs --equivalent-gold
~~~

`rune-features` 单独核对动作输入，`rune-net` 直接用 Python 的输入核对网络，`rune` 同时验证两者。报告原始下标差异。仅当来源卡牌、附加记录、目标或升级预览、动作特征和先验均相同，且两边分差都小于 0.0001 时，测试才将不同下标单列为等价副本。默认严格核对金币奖励的下标。可选的 `--equivalent-gold` 会单独统计两份完全相同的金币奖励，要求金额、全部公开特征和先验一致、无附加记录、无目标，且两边分差均小于 0.0001。运行时始终对原始分数取最大。

### 构建双职业安装包

安装 .NET 9 SDK 和 PowerShell 7，首次构建需还原离线校验工具的 Mono.Cecil 0.11.6。将三份权重放入 models 后运行以下命令。脚本生成目录、清单和可选 ZIP，检查文件、模型格式及程序集，不会部署到游戏或上传工坊。

~~~powershell
./scripts/build_forestcraft.ps1 -Sts2Dir 'F:\Program Files (x86)\Steam\steamapps\common\Slay the Spire 2' -Zip
dotnet run --project shadowverse/Tests/Parity -c Release -- backends dist/SpireAdvisorForestcraft
~~~

可在准备好的 v0.115.0 无头环境中做跨职业测试。下列脚本在同一个测试进程内依次运行巫师、妖精、巫师，使用安装包里的模型，核对职业选择、候选顺序和动作来源。测试不涉及桌面热键与窗口显示。Windows 测试在引擎副本中略过 Godot 原生回调的空实现补丁。两个职业都验证别西卜开局，只有妖精沿用 C40 的三幕限制。

~~~powershell
python -B shadowverse/Tests/Audit/dual_run.py --r3-root $r3 --game-dir $headlessGame
~~~

### 妖精离线对拍

`$headlessGame` 需包含与评测匹配的 v0.115.0 游戏程序集、模组及解包的 res，测试档案与用户游戏存档隔离。对拍使用原生 80 张牌池。用 RitsuLib 0.6.23 独立编译参考宿主时，需在无头宿主的 UiCallStubber 中略过生成的 Godot 原生回调，具体方法名见 `Tests/Audit/replay.py`。顾问不会改动玩家的牌池设置。

~~~powershell
$env:STS2_GAME_DIR = $headlessGame
$env:STS2_DLL = Join-Path $r3 'engine/Sts2Headless/bin/Release/net9.0/Sts2Headless.dll'
$env:STS2_USER_DIR = Join-Path $PWD 'shadowverse/Tests/work/profile'
$frames = 'shadowverse/Tests/work/forest.bin'
$clear = 'shadowverse/Tests/work/clear.bin'
python -B shadowverse/tools/reference_frames.py $policy --r3-root $r3 --output $frames --games 7
python -B shadowverse/tools/reference_clear.py $learner $frames --r3-root $r3 --output $clear
dotnet run --project shadowverse/Tests/Parity -c Release -- models/forestcraft-r3.safetensors $frames --equivalent-previews
dotnet run --project shadowverse/Tests/Parity -c Release -- clear dist/SpireAdvisorForestcraft $frames $clear
python -B shadowverse/Tests/Audit/replay.py $frames --r3-root $r3 --game-dir $headlessGame --games 7
~~~

策略测试默认严格比较首选下标。可选的 `--equivalent-previews` 允许单独统计近似平分的进化预览，要求原牌、附加状态、预览和动作特征相同，且两边分差均小于 0.0001，动作各自单独成组。无论是否开启该参数，等价分组必须完全一致，分数误差上限为 `0.001 + 0.00001 × |参考分数|`，概率绝对误差上限为 0.0001。运行时选择规则保持不变。

已有格式和编号兼容的 `R3P1` 轨迹时，可固定局面复算，避免不同模型选牌后到达不同局面。以下示例中 `$inputFrames` 为原始文件，`--fp64` 用于排查浮点差异，不改变游戏运行时精度。复算所得动作不能用于复现原局路线。

~~~powershell
python -B shadowverse/tools/rescore_frames.py $policy $inputFrames --r3-root $r3 --output $frames
python -B shadowverse/tools/rescore_frames.py $policy $inputFrames --r3-root $r3 --output $frames.fp64 --fp64
~~~

### 1.6.0 权重更新（emaR64250）

2026-12-20。妖精策略更新到 emaR64250（v261685），通关率使用 R59 学习端 v261690。预测比冻结策略晚 5 次更新。学习端备份来自 `saved/rot59_watch1797756262994559294/state.tar.zst` 中的 `runs/rotation/latest.pt`。C40 编码器、顾问 DLL 和巫师 v36 第 8,280 批权重保持不变。已载入的对局继续使用原模型，重新进入对局时顾问会重新读取清单。

| 文件 | SHA-256 |
| --- | --- |
| emaR64250/frozen.pt | `0fea1b0716767ef76a507f8aead28d8b6bb6bd30e9ab9dca83fe4f50c7d127ef` |
| R59 学习端 latest.pt | `c2f8901a361b49d47316224bb6be24d1af7477d0c51bfd63aca3161485821800` |
| forestcraft-r3.safetensors | `9c1ccaabcee58c173f5fe76d9ee8f5fe4cb04c72860e706d748772f4cae0095f` |
| forestcraft-clear.safetensors | `7c24897efcc33b6c4e22d61a4328ad66dab7411ebda5bc35f4d8beb72e06cfca` |
| runecraft-v36.safetensors | `5612c694202d6a63794788f6ae67b43564ea2ed9ab02be79dddec68682f1d6ef` |

- 训练端 `daily64250` 评测共 210 局，129 局打完四个常规首领（61.43%），68 局遇到别西卜，19 局击败别西卜（占全部开局 9.05%，占遇敌局 27.94%）。卡住 0 局。

- 本机影之诗 1.7.1 隔离测试连续运行巫师、妖精、巫师三局，共 2,365 次决策，2,220 次评分，包含 91 次妖精通关率预测。职业切换与动作映射正常，妖精 997 个多选局面的输入与 C40 参考宿主一致。未在图形客户端测试热键。
- 用新策略复算 2,552 个 C40 局面和 5,896 个 C38 局面，共 8,448 个局面、76,377 个候选。首选和动作分组与 Python 参考完全一致，最大概率绝对误差 0.000036180。
- 642 次通关率预测的最大概率绝对误差为 0.000000487。7,513 次战斗内决策和 293 次单选未发起新预测。启用和关闭预测时，策略分数及概率逐位一致。

### 1.6.0 权重更新（emaR64000）

2026-12-20。妖精策略和通关率预测同步到 v261435，沿用 C40 编码器。学习端备份来自 `saved/rot59_watch1797754104136779893/state.tar.zst` 中的 `runs/rotation/latest.pt`。冻结策略的 162 个 EMA 张量和另 1 个状态张量与学习端存档逐项一致。顾问 DLL 与巫师 v36 第 8,280 批权重保持不变。已载入的对局继续使用原模型，重新进入对局时顾问会重新读取清单。

| 文件 | SHA-256 |
| --- | --- |
| emaR64000/frozen.pt | `ed5ff33cd72cef27fa57063c6955748b0ee95bf368320703abe62bc943e93727` |
| R59 学习端 latest.pt | `9ae34e8ad277af8a14752ed9476f53854bb7d05d6af5a97be0f1b904bf32a131` |
| forestcraft-r3.safetensors | `7eeec6e87bb483fa555466abbed86cdd75349e787ca8b99a028717f83a383d70` |
| forestcraft-clear.safetensors | `778039bf45b5947ab524c56e82bf05388f6a16f0894a903d80a33961106cf0a4` |
| runecraft-v36.safetensors | `5612c694202d6a63794788f6ae67b43564ea2ed9ab02be79dddec68682f1d6ef` |

- 训练端 `stage64000` 评测共 1,050 局，646 局打完四个常规首领（61.52%），301 局遇到别西卜，71 局击败别西卜（占全部开局 6.76%，占遇敌局 23.59%）。卡住 5 局。
- 本机影之诗 1.7.1 隔离测试连续运行巫师、妖精、巫师三局，共 2,348 次决策，2,201 次评分，包含 90 次妖精通关率预测。职业切换与动作映射正常，妖精 978 个多选局面的输入与 C40 参考宿主一致。未在图形客户端测试热键。
- 用新策略复算 2,552 个 C40 局面和 5,896 个 C38 局面，共 8,448 个局面、76,377 个候选。首选和动作分组与 Python 参考完全一致，最大概率绝对误差 0.000030518。
- 642 次通关率预测的最大概率绝对误差为 0.000000592。7,513 次战斗内决策和 293 次单选沿用上次预测。启用和关闭预测时，策略分数及概率逐位一致。

### 1.6.0 初版验证记录（emaR63750）

2026-12-20。妖精更新到 C40，策略为 emaR63750（v261185）。冻结策略没有通关率分支，预测使用本次取回的 R59 学习端 v261245，晚 60 次更新。来源为 `saved/rot59_watch1797752690730982607/state.tar.zst` 中的 `runs/rotation/latest.pt`。巫师仍为 v36 第 8,280 批。

| 文件 | SHA-256 |
| --- | --- |
| emaR63750/frozen.pt | `eb8aae881e987653c48defd46c3a05a2fe6d707e81c109bcb4c41cb991fdaac5` |
| R59 学习端 latest.pt | `b38ffad39b4196e1254924b6ecf3ec96a37ac3379697908ead79c423ea01d2a7` |
| forestcraft-r3.safetensors | `4bf514838743c124543c56debb5379d044c6ae0be651e5347b375744ba4d87d6` |
| forestcraft-clear.safetensors | `3f3ab2653d30bcfa127946c42bf59c32d318809f6408267eb963dca2db4e3f63` |
| runecraft-v36.safetensors | `5612c694202d6a63794788f6ae67b43564ea2ed9ab02be79dddec68682f1d6ef` |

- 训练端 `daily63750/verified.json` 使用影之诗 1.7.0、进阶 10。210 局中 136 局打完四个常规首领（64.76%），63 局遇到别西卜（30.00%），17 局击败别西卜（占全部开局 8.10%，占遇敌局 26.98%），1 局卡住。日测与上次 1,050 局阶段评测的样本不同。
- 本机影之诗 1.7.1 隔离测试中，连续运行巫师、妖精、巫师三局。共 2,387 次决策、2,244 次模型评分，包含 89 次妖精通关率预测，动作映射正常。妖精 1,021 个多选局面的输入全部与 C40 参考宿主一致，其中 54 个局面正在收集印记，45 个有非零进度。
- 另用 emaR63750 生成两局 C40 轨迹，共 2,552 次决策，覆盖 463 个可以收集印记的局面，其中 394 个有非零进度。复算 5,896 个 C38 旧局面，合计 8,448 个局面、76,377 个候选。与 Python 比较，首选和分组全部相同，最大概率绝对误差 0.000045791。
- 巫师 1,938 个参考局面、16,455 个动作的输入无差异。17 次首选下标差异来自 16 次等价卡牌和 1 次同额金币。未在图形客户端测试热键。
- 642 次通关率预测的最大概率绝对误差为 0.000000435。7,513 次战斗内决策与 293 次单选未更新预测。启用和关闭预测时，策略分数及概率逐位相同。

### 1.5.0 验证记录

2026-12-20。妖精策略与通关率预测均为 R58 的 v260435。学习端备份来自 `saved/rot58_watch1797744748192639501/state.tar.zst` 的 `runs/rotation/latest.pt`。162 个 EMA 张量和另 1 个状态张量均与冻结策略逐项一致。巫师继续使用 v36 第 8,280 批。

| 文件 | SHA-256 |
| --- | --- |
| emaR63000/frozen.pt | `417adbbfea3dcad677a512e440a4a009fd2b6fdb226bd7508e764f42e62fb39b` |
| forestcraft-r3.safetensors | `d85070162d3a963134f603d14013bba33bb0fd158ab303eb1316b5577c8f4705` |
| R58 学习端 latest.pt | `90a9c634e897c0d232f8d8df7742f05800e81cadd3ff3b31fb3dd949d302bd1e` |
| forestcraft-clear.safetensors | `4dac57d7d76514e58c373f8347770f66950a6b848399402c2bb6e36bda6c0d43` |
| runecraft-v36.safetensors | `5612c694202d6a63794788f6ae67b43564ea2ed9ab02be79dddec68682f1d6ef` |

- 训练端 `stage63000/verified.json` 使用影之诗 1.7.0、RitsuLib 0.6.18 和进阶 10。1,050 局中 641 局打完四个常规首领（61.05%），299 局遇到别西卜，65 局击败别西卜（占全部开局 6.19%，占遇敌局 21.74%），另有 6 局卡住。专项评测只把击败别西卜算作成功。
- 本机使用影之诗 1.7.1、RitsuLib 0.6.23 和 MinionLib 0.7.1。按 v260435 复算 7,474 个旧局面和 5,896 个新局面，共 122,333 个候选。单精度比较仅有 1 次等价进化预览的首选下标差异，分组完全一致，最大概率绝对误差 0.000067532。战斗外评分层改用双精度累加，保留原有误差阈值。
- 新局面来自用 emaR62750 生成的 5 局 C38 轨迹，包含 89 个附魔、184 个移除和 33 个变换候选。使用 emaR63000 对相同局面复算时，所有首选都与 Python 一致。
- 巫师在 1,938 个参考局面、16,455 个动作上验证，输入差异为 0。17 次首选下标差异中有 16 次等价卡牌和 1 次同额金币。
- 上述 5 局的 5,896 次回放中，编码器和游戏扫描器与参考宿主的公开输入完全一致。共执行 538 次影之诗专属操作。旧轨迹另以双精度复算 7,474 次，首选无差异。独立通关率预测 538 次，最大概率绝对误差 0.000000745。其余 6,675 次战斗决策和 261 次单选没有发起新预测。
- 本机进阶 10 隔离测试连续运行巫师、妖精、巫师三局。2,546 次决策、2,406 次评分，含 93 次妖精通关率预测。妖精 1,183 个多选局面逐帧对比一致，职业切换与动作映射正常。第二局到达第 50 层，第三局选择「触碰空白扉页」后继续运行。已检查别西卜预兆字段与回合伤害预览方法的绑定。未在图形客户端测试热键。

### 1.4.1 验证记录

**1.4.1 兼容性修复**　影之诗 1.7.0 增加了新的回合伤害预览重载。顾问按完整签名绑定原有的三参数方法，修复进入战斗时报 `AmbiguousMatchException` 并暂停推荐的问题。升级时只需替换顾问 DLL 和版本清单，三份模型保持 1.4.0 的版本。

- 已在隔离环境使用本机影之诗 1.7.0 的 DLL 和配套本地化文件，依次运行巫师、妖精、巫师三局。共 1,383 次决策、1,291 次模型评分、92 次通关率预测，动作映射无差异。测试覆盖进化、超进化、融合和右键能力。
- 启动测试会先验证首领面板方法绑定。旧版无头宿主也需按参数类型选择三参数的 `DownfallTurnDamagePreview.Calculate`，同时在测试中跳过 `VfxFrameBudget.Initialize`。顾问正式版保留游戏自身的特效设置。本次未在图形客户端操作热键。

### 1.4.0 模型验证记录

2026-12-19 更新到 1.4.0。训练端的评测集、模组版本和局数各不相同，成绩仅描述各自的评测结果。

| 文件 | 版本 | SHA-256 |
| --- | --- | --- |
| emaR54000/frozen.pt | 251435 | `07b568df4b605b0beadb80ecf461a93ef9fbf196cae78a1d9e896d908d2804f7` |
| forestcraft-r3.safetensors | 251435 | `57f669b3f9ec4cc07905cf96e41bd54d162b380f70fd3f33e29b66a476a68a27` |
| R44 学习端 latest.pt | 251435 | `5e0f642d2feb81ecdc917752192242101376ce1da006823b5dfc50655afde17d` |
| forestcraft-clear.safetensors | 251435 | `f4c40582caaf7b9f0496074b76ed8b1d65e887c6838bcf83e63167adcce6aaa6` |
| 法师 v36 latest.pt | 8280 | `82f7f308573e041e30609d5336122c580b4bc1695d1fc5aee4a88acacf9b2155` |
| runecraft-v36.safetensors | 8280 | `5612c694202d6a63794788f6ae67b43564ea2ed9ab02be79dddec68682f1d6ef` |

- 妖精策略与通关率预测同为 v251435。学习端备份来自 `saved/rot44_watch1797653186551533553/state.tar.zst` 中的 `runs/rotation/latest.pt`，其中 162 个 EMA 张量和剩余 1 项状态均与冻结策略一致。训练端 `stage54000` 正式评测 1,050 局通关 702 局（66.86%），其中卡住 4 局。
- 使用已通过独立回放验证的 7 局旧轨迹，按 C34 重新计算 7,474 次决策、67,558 个候选。与 Python 单精度及双精度参考的首选、分组均完全一致。单精度比较中，第 1,768 个局面的动作概率最大绝对误差 0.00014776，超过原定上限 0.0001。双精度参考全量比较的最大概率绝对误差 0.000018597，满足原上限。保留单精度诊断和阈值。
- 通关率 538 次多选预测与 Python 最大绝对误差 0.000000824。6,675 次战斗内和 261 次单选决策均未产生新预测。开关预测后动作评分和概率逐位一致。
- 巫师 v36 使用第 8,280 批原始模型，训练端开发集 48 局中 27 局标记为通关。用配套的 v36 宿主生成 3 个完整对局，共 1,938 次决策、16,455 个候选。17 列动作特征全部通过，最大分数绝对误差 0.0000827312，最大概率绝对误差 0.0000144243。首选下标差异 17 次，其中 16 次为等价卡牌副本，另 1 次为两份 10 金币奖励的近似平分。后者在默认严格检查中报告差异。
- 解压安装包后，在两套 v0.115.0 无头环境分别连续运行巫师、妖精、巫师三局。旧测试环境共 3,648 次决策，使用本机当前影之诗 DLL 的隔离环境共 1,687 次决策。职业切换和候选动作映射正常。本次未测试图形界面和桌面热键。
