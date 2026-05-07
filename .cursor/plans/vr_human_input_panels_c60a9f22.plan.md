---
name: VR Human Input Panels
overview: 为8个VR实验任务扩展WSHumanInputDialog，增加任务专属输入面板（5档Likert置信度、选择控件、文字输入等），加入跳过休息按钮、anchor试次真值提示、更随机的RGB初始值、以及详细中文实验指引，确保新UI不遮挡刺激物。
todos:
  - id: confidence-likert
    content: 将 confidenceSlider 改为 1-5 整数 Likert 量表，更新标签文案和 confidence 值映射
    status: completed
  - id: distance-anchor
    content: distance_compression 和 horizon_cue_integration 的 anchor 试次（trialId<3）在提示中显示真实距离
    status: completed
  - id: depth-jnd-panel
    content: 新增 depth_jnd_staircase 输入面板（A/B选择 + 置信度）
    status: completed
  - id: horizon-panel
    content: 新增 horizon_cue_integration 输入面板（复用距离输入 + anchor真值 + 置信度）
    status: completed
  - id: weight-panel
    content: 新增 visual_weight_judgment 面板（A/B/相等三选一 + 判断依据多选 + 置信度）
    status: completed
  - id: crowding-panel
    content: 新增 visual_crowding 面板（字母输入框 + 置信度）
    status: completed
  - id: numerosity-enhance
    content: numerosity_comparison 面板增加"相等"选项
    status: completed
  - id: change-detection-panel
    content: 新增 change_detection 面板（有/无变化 + 变化类型选择 + 置信度）
    status: completed
  - id: color-random-rgb
    content: color_constancy_adjustment 的 RGB 初始值增加随机偏移
    status: completed
  - id: skip-rest-visibility
    content: WSOrchestratorPanel 在休息阶段自动显示跳过休息按钮
    status: completed
  - id: chinese-instructions
    content: 更新所有任务的 preTaskMessage 和 taskPromptText 为详细中文指引
    status: completed
  - id: prefab-fallback
    content: 为新增 UI Group 提供运行时自动创建 fallback（与 EnsureColorWidgets 同模式）
    status: completed
isProject: false
---

# VR 实验人类输入面板全面扩展

## 现状分析

当前 [WSHumanInputDialog.cs](Assets/Scripts/UI/WorldSpace/WSHumanInputDialog.cs) 仅支持 5 种任务的输入：

- distance_compression: 距离输入 + 连续置信度滑条
- semantic_size_bias / numerosity_comparison: A/B Toggle 复用
- material_roughness: 粗糙度滑条
- color_constancy_adjustment: RGB 三滑条

**缺失的任务面板**: depth_jnd_staircase、horizon_cue_integration、visual_weight_judgment、visual_crowding、change_detection 在 `WaitingForInput` 时会走到 else 分支显示"当前任务类型未提供人类输入面板"，无法提交。

**核心改动点**: 全部集中在 `WSHumanInputDialog.cs` 的 `PrepareDialogForTask` / `SubmitCurrent` 及对应的 Publish 方法和 Answer 类。

---

## 一、统一置信度改为 5 档 Likert 量表

**现状**: `confidenceSlider` 为 0~~1 连续滑条。~~  
~~**目标**: 改为 1~~5 整数档（1=非常不确定, 5=非常确定），映射到 confidence = level/5.0f。

**改法**: 修改 `PrepareDialogForTask` 中 `confidenceSlider` 的初始化：

```csharp
confidenceSlider.wholeNumbers = true;
confidenceSlider.minValue = 1f;
confidenceSlider.maxValue = 5f;
confidenceSlider.value = 3f;
```

`UpdateConfidenceLabel` 改为显示 "置信度: 3/5 (一般确定)" 等文案。  
`SubmitCurrent` 中 `confidence = confidenceSlider.value / 5f`。

---

## 二、各任务面板扩展

### 1. distance_compression (已有面板 -- 增强)

- **已有**: 距离输入框 + 置信度
- **新增**: anchor 试次（前 3 个 trialId=0,1,2）在 `taskPromptText` 中显示真实距离提示，如"本次为校准试次，目标真实距离为 X 米，请据此校准您的距离感"
- **实现**: `OnTrialLifecycle` 已可拿到 `data.trialConfig`（`TrialSpec`），读取 `trueDistanceM` 字段；当 `trialId < 3` 时拼入提示

### 2. depth_jnd_staircase (新增面板)

- **当前**: 靠 `XRDepthJndHumanInputBridge`（手柄 X/Y 选 A/B），无 WorldSpace 面板
- **新增**: sizeBiasGroup 同款 A/B Toggle 复用（或新增 `depthJndGroup`），标签改为"A(左)更近 / B(右)更近" + Likert 置信度
- **Answer**: `DepthAnswer { closer, confidence }`

### 3. horizon_cue_integration (新增面板)

- **当前**: 依赖 `HumanInputKeyboardBridge` 发默认距离，无面板
- **新增**: 复用 `distanceGroup`（距离输入框），anchor 试次（前 3 个 trialId=0,1,2）显示真值提示
- **Answer**: 复用 `DistanceAnswer`

### 4. color_constancy_adjustment (已有面板 -- 增强)

- **已有**: RGB 三滑条 + 置信度
- **新增**: 初始 RGB 随机化 -- 在 `PrepareDialogForTask` 的 `isColor` 分支中，将 startColor 的 R/G/B 各加一个 Random.Range(-0.25f, 0.25f) 偏移并 clamp，避免每次都从同一个灰开始，降低被试复现上次位置的可能性
- **注意**: 不能太随机以至于难以调出目标灰色，偏移量限制在 ±0.25

### 5. visual_weight_judgment (新增面板)

- **新增**: `weightGroup` 包含:
  - 三选一 Toggle: "A(左)更重" / "B(右)更重" / "相等"
  - 判断依据多选 Toggle: "大小" / "材质" / "光感(明暗)" / "其他"
  - Likert 置信度
- **Answer**: `WeightJudgmentAnswer { heavier, confidence, judgmentBasis[] }`
- 需在 `WeightAnswer` 基础上扩展 `judgment_basis` 字段

### 6. visual_crowding (新增面板)

- **新增**: `crowdingGroup` 包含:
  - TMP_InputField: 输入单个目标字母（限制 1 字符、自动大写）
  - Likert 置信度
- **Answer**: `LetterAnswer { letter, confidence }`

### 7. numerosity_comparison (已有面板 -- 增强)

- **已有**: 复用 sizeBiasGroup 的 A/B Toggle（A=Left, B=Right）
- **新增**: 增加"相等"选项（第三个 Toggle）
- 置信度已改为 5 档

### 8. change_detection (新增面板)

- **新增**: `changeDetectionGroup` 包含:
  - 是否变化: Toggle "有变化" / "无变化"
  - 变化类型 (仅当"有变化"时显示): Toggle 组 "出现" / "消失" / "移动" / "替换"
  - Likert 置信度
- **Answer**: `ChangeDetectionAnswer { changed, category, confidence }`

---

## 三、跳过休息按钮

**现状**: `WSOrchestratorPanel` 已有 `skipRestButton` 绑定 `orchestrator.SkipRest()`，**功能已存在**。  
**需要确认**: 该按钮在 VR 场景中是否可见可交互。若不可见，需在 Prefab 层确保 `WSOrchestratorPanel` 在休息阶段自动显示跳过按钮。

**改法**: 在 `WSOrchestratorPanel.OnOrchestratorState` 中，当 state == `WaitingForRest` 时高亮/显示 skipRestButton；其他状态隐藏。

---

## 四、详细中文实验指引

**现状**: `preTaskMessage` 已有简短中文指引，但不够详细。  
**改法**: 两层改动：

1. **Playlist asset**: 更新 `TaskPlaylist1.asset` 中每个 entry 的 `preTaskMessage`，写入详细步骤说明
2. **WSHumanInputDialog.taskPromptText**: 更新每个任务的默认提示文案，确保小白也能理解

每个任务的详细指引示例：

- distance_compression: "请观察前方出现的物体。估计它距离您有多远（单位：米）。前3次为校准试次，会告诉您真实距离，请据此校准感觉。之后请独立判断。调节置信度表示您对估计的把握程度（1=猜测, 5=非常确定）。"
- depth_jnd_staircase: "前方左右各有一个球体，请判断哪个离您更近。选择A(左)或B(右)，并设置置信度。"
- 其余类推，在实现时逐一编写完整文案

---

## 五、防遮挡策略

核心原则：**输入面板仅在 `WaitingForInput` 状态（刺激物观察结束后）才显示**，且在刺激物呈现期间完全隐藏。

- `WSHumanInputDialog` 已遵循此逻辑（`OnTrialLifecycle` 中仅 `WaitingForInput` 时 `ShowDialog`）
- 新增的 Group 节点遵循同样的 `SetActive` 管理
- `WSTaskMessagePanel`（preTask 指引）有 `preTaskDisplayDuration` 自动隐藏机制，不会与试次重叠
- 对于 visual_crowding 等需要先观察后作答的任务，面板在字母消失后才弹出（由 TaskRunner 发 `WaitingForInput` 控制时机）
- Canvas `sortingOrder = 100`、`alwaysOnTop = true` 确保面板弹出时一定可见

---

## 六、关键文件清单


| 文件                                                    | 改动                                                               |
| ----------------------------------------------------- | ---------------------------------------------------------------- |
| `Assets/Scripts/UI/WorldSpace/WSHumanInputDialog.cs`  | 主战场：新增 5 个任务 Group、5 档置信度、anchor 真值提示、RGB 随机化、所有 Publish/Answer  |
| `Assets/Scripts/UI/WorldSpace/WSOrchestratorPanel.cs` | skipRest 按钮在休息阶段自动显示                                             |
| `Assets/Resources/PlayLists/TaskPlaylist1.asset`      | 更新 preTaskMessage 为详细中文指引                                        |
| `Assets/Prefabs/HumanInput.prefab`                    | 需要在 Unity Editor 中手动添加新 UI Group 节点并绑定引用（代码侧提供运行时 fallback 自动创建） |


