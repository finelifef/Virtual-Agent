using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using TMPro;
using VRPerception.Infra.EventBus;
using VRPerception.Perception;
using VRPerception.Tasks;

namespace VRPerception.UI
{
    /// <summary>
    /// 世界空间人类输入面板（uGUI 版）——支持全部 8 个 Playlist 任务
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    public class WSHumanInputDialog : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private EventBusManager eventBus;
        [SerializeField] private bool autoFindEventBus = true;

        [Header("UI Roots")]
        [Tooltip("弹窗根节点（整体显示/隐藏用）")]
        [SerializeField] private GameObject dialogRoot;
        [Tooltip("遮罩背景，可选")]
        [SerializeField] private GameObject backdrop;

        [Header("Common Widgets")]
        [SerializeField] private TMP_Text taskLabel;
        [SerializeField] private TMP_Text trialLabel;
        [SerializeField] private TMP_Text taskPromptText;
        [SerializeField] private Slider confidenceSlider;
        [SerializeField] private TMP_Text confidenceValueText;
        [SerializeField] private Button submitButton;
        [SerializeField] private Button skipButton;

        [Header("Distance Compression / Horizon Cue")]
        [SerializeField] private GameObject distanceGroup;
        [SerializeField] private TMP_InputField distanceInput;

        [Header("Semantic Size Bias / Numerosity / Depth JND")]
        [SerializeField] private GameObject sizeBiasGroup;
        [SerializeField] private Toggle optionAToggle;
        [SerializeField] private Toggle optionBToggle;
        [SerializeField] private Toggle optionEqualToggle;
        [SerializeField] private ToggleGroup sizeToggleGroup;

        [Header("Material Roughness")]
        [SerializeField] private GameObject roughnessGroup;
        [SerializeField] private Slider roughnessSlider;
        [SerializeField] private TMP_Text roughnessValueText;

        [Header("Color Constancy (Adjustment)")]
        [SerializeField] private GameObject colorGroup;
        [SerializeField] private Slider colorRSlider;
        [SerializeField] private Slider colorGSlider;
        [SerializeField] private Slider colorBSlider;
        [SerializeField] private TMP_Text colorRValueText;
        [SerializeField] private TMP_Text colorGValueText;
        [SerializeField] private TMP_Text colorBValueText;
        [SerializeField] private Image colorPreviewImage;

        [Header("Visual Weight Judgment")]
        [SerializeField] private GameObject weightGroup;
        [SerializeField] private Toggle weightAToggle;
        [SerializeField] private Toggle weightBToggle;
        [SerializeField] private Toggle weightEqualToggle;
        [SerializeField] private ToggleGroup weightToggleGroup;
        [SerializeField] private Toggle basisSizeToggle;
        [SerializeField] private Toggle basisMaterialToggle;
        [SerializeField] private Toggle basisLightnessToggle;
        [SerializeField] private Toggle basisOtherToggle;
        [SerializeField] private TMP_InputField cueAppearanceRatioInput;
        [SerializeField] private TMP_InputField cueSizeRatioInput;
        [SerializeField] private TMP_InputField cueLightingRatioInput;
        [SerializeField] private TMP_Text cueRatioHintText;

        [Header("Visual Crowding")]
        [SerializeField] private GameObject crowdingGroup;
        [SerializeField] private TMP_InputField letterInput;

        [Header("Change Detection")]
        [SerializeField] private GameObject changeDetectionGroup;
        [SerializeField] private Toggle changedYesToggle;
        [SerializeField] private Toggle changedNoToggle;
        [SerializeField] private ToggleGroup changedToggleGroup;
        [SerializeField] private GameObject changeTypeSubGroup;
        [SerializeField] private Toggle changeAppearToggle;
        [SerializeField] private Toggle changeDisappearToggle;
        [SerializeField] private Toggle changeMoveToggle;
        [SerializeField] private Toggle changeReplaceToggle;
        [SerializeField] private ToggleGroup changeTypeToggleGroup;

        [Header("Motion Gate (Roughness)")]
        [Tooltip("当 trial.requireHeadMotion=true 时，是否要求头动达到阈值才允许提交。")]
        [SerializeField] private bool enableHeadMotionGate = true;
        [Tooltip("要求头部 yaw 峰峰值（度），达到后才可提交。")]
        [SerializeField] private float requiredYawRangeDeg = 20f;
        [SerializeField] private TMP_Text motionGateHint;

        [Header("UX Settings")]
        [SerializeField] private bool autoFocusInput = true;
        [SerializeField] private TMP_Text errorHint;
        [SerializeField] private bool onlyShowForColorConstancyAdjustment = false;

        [Header("Rendering Settings")]
        [SerializeField] private int canvasSortingOrder = 100;
        [SerializeField] private bool alwaysOnTop = false;

        [Header("Placement")]
        [Tooltip("显示输入面板时自动避开视野中心，减少遮挡刺激区域。")]
        [SerializeField] private bool avoidCenterOcclusion = true;
        [Tooltip("优先放在视野下方的本地偏移（相机局部坐标）。")]
        [SerializeField] private Vector3 preferredLocalOffset = new Vector3(0f, -0.22f, 1.3f);
        [Tooltip("当检测到中心遮挡时，左右偏移量。")]
        [SerializeField] private float horizontalNudge = 0.28f;
        [Tooltip("当检测到中心遮挡时，下移偏移量。")]
        [SerializeField] private float verticalNudge = 0.14f;
        [Tooltip("视口中需要避免遮挡的中心区域。")]
        [SerializeField] private Rect centerBlockedViewport = new Rect(0.34f, 0.34f, 0.32f, 0.32f);
        [Tooltip("等待输入期间持续跟随头显并保持避挡位置。")]
        [SerializeField] private bool followHeadWhileAwaitingInput = true;

        private bool _awaitingInput;
        private string _taskId = string.Empty;
        private int _trialId = -1;
        private float _awaitingInputSinceRealtime;
        private Coroutine _ensureSubscribeRoutine;
        private Canvas _canvas;
        private TrialSpec _currentTrialSpec;

        // Motion gate state
        private bool _requireHeadMotion;
        private bool _yawInit;
        private float _lastYawDeg;
        private float _unwrappedYawDeg;
        private float _minYawDeg;
        private float _maxYawDeg;

        private ColorAdjustableTarget _colorTarget;

        // 环形 RGB slider：每个通道独立的随机偏移量，
        // 真实值 = (sliderValue + offset) % 256
        private int _colorOffsetR;
        private int _colorOffsetG;
        private int _colorOffsetB;

        private static readonly string[] ConfidenceLabels = {
            "1/5 极度不自信",
            "2/5 缺乏自信",
            "3/5 中度自信",
            "4/5 高度自信",
            "5/5 绝对自信"
        };

        #region Lifecycle

        private void Awake()
        {
            _canvas = GetComponent<Canvas>();
            if (_canvas != null)
            {
                _canvas.renderMode = RenderMode.WorldSpace;
                if (_canvas.worldCamera == null && Camera.main != null)
                    _canvas.worldCamera = Camera.main;
                _canvas.sortingOrder = canvasSortingOrder;
                if (alwaysOnTop)
                {
                    _canvas.overrideSorting = true;
                    _canvas.sortingOrder = canvasSortingOrder;
                }
                if (GetComponent<TrackedDeviceGraphicRaycaster>() == null)
                    gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();
            }

            if (autoFindEventBus && eventBus == null)
                eventBus = EventBusManager.Instance;

            HideDialog();
            HookUIEvents(true);
            UpdateConfidenceLabel(confidenceSlider != null ? confidenceSlider.value : 3f);
        }

        private void OnEnable()
        {
            SubscribeEvents();
            if (_ensureSubscribeRoutine == null)
                _ensureSubscribeRoutine = StartCoroutine(EnsureSubscribe());
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
            if (_ensureSubscribeRoutine != null)
            {
                StopCoroutine(_ensureSubscribeRoutine);
                _ensureSubscribeRoutine = null;
            }
        }

        private void OnDestroy()
        {
            HookUIEvents(false);
        }

        #endregion

        #region Event Subscription

        private void SubscribeEvents()
        {
            eventBus?.TrialLifecycle?.Subscribe(OnTrialLifecycle);
        }

        private void UnsubscribeEvents()
        {
            eventBus?.TrialLifecycle?.Unsubscribe(OnTrialLifecycle);
        }

        private IEnumerator EnsureSubscribe()
        {
            const float timeout = 3f;
            float start = Time.realtimeSinceStartup;

            if (eventBus == null && autoFindEventBus)
            {
                while (eventBus == null && Time.realtimeSinceStartup - start < timeout)
                {
                    yield return null;
                    eventBus = EventBusManager.Instance;
                }
            }

            if (eventBus == null) yield break;

            while (eventBus.TrialLifecycle == null && Time.realtimeSinceStartup - start < timeout)
                yield return null;

            if (eventBus.TrialLifecycle != null)
            {
                eventBus.TrialLifecycle.Unsubscribe(OnTrialLifecycle);
                eventBus.TrialLifecycle.Subscribe(OnTrialLifecycle);
            }

            _ensureSubscribeRoutine = null;
        }

        private void OnTrialLifecycle(TrialLifecycleEventData data)
        {
            if (data == null) return;

            if (data.state == TrialLifecycleState.WaitingForInput)
            {
                if (!ShouldShowForTask(data.taskId))
                {
                    _awaitingInput = false;
                    HideDialog();
                    return;
                }

                _awaitingInput = true;
                _taskId = data.taskId;
                _trialId = data.trialId;

                _requireHeadMotion = false;
                _currentTrialSpec = null;
                if (data.trialConfig is TrialSpec ts)
                {
                    _requireHeadMotion = ts.requireHeadMotion;
                    _currentTrialSpec = ts;
                }

                _awaitingInputSinceRealtime = Time.realtimeSinceStartup;
                Debug.Log($"[WSHumanInputDialog] WaitingForInput task={_taskId} trial={_trialId} prefabBindings: confidenceSlider={(confidenceSlider!=null)}, weightGroup={(weightGroup!=null)}, crowdingGroup={(crowdingGroup!=null)}, changeDetectionGroup={(changeDetectionGroup!=null)}, optionEqualToggle={(optionEqualToggle!=null)}");
                EnsureCommonWidgets();
                PrepareDialogForTask(_taskId, data.humanInputPrompt);
                ShowDialog();
            }
            else if (data.state == TrialLifecycleState.Completed ||
                     data.state == TrialLifecycleState.Failed ||
                     data.state == TrialLifecycleState.Cancelled)
            {
                _awaitingInput = false;
                HideDialog();
            }
        }

        private bool ShouldShowForTask(string taskId)
        {
            if (!onlyShowForColorConstancyAdjustment) return true;
            return string.Equals(taskId, "color_constancy_adjustment", StringComparison.OrdinalIgnoreCase);
        }

        #endregion

        #region Dialog Preparation

        private void PrepareDialogForTask(string taskId, string customPrompt = null)
        {
            bool isDistance = Eq(taskId, "distance_compression");
            bool isDepthJnd = Eq(taskId, "depth_jnd_staircase");
            bool isHorizon = Eq(taskId, "horizon_cue_integration");
            bool isSizeBias = Eq(taskId, "semantic_size_bias");
            bool isRoughness = !string.IsNullOrWhiteSpace(taskId) && taskId.StartsWith("material_roughness", StringComparison.OrdinalIgnoreCase);
            bool isColor = Eq(taskId, "color_constancy_adjustment");
            bool isNumerosity = Eq(taskId, "numerosity_comparison");
            bool isWeight = Eq(taskId, "visual_weight_judgment");
            bool isCrowding = Eq(taskId, "visual_crowding");
            bool isChange = Eq(taskId, "change_detection");

            bool usesDistanceGroup = isDistance || isHorizon;
            bool usesSizeBiasGroup = isSizeBias || isNumerosity || isDepthJnd;

            if (taskLabel != null) taskLabel.text = $"Task: {GetTaskDisplayName(taskId)}";
            if (trialLabel != null) trialLabel.text = $"Trial: {_trialId + 1}";
            if (errorHint != null) errorHint.text = string.Empty;
            if (motionGateHint != null) motionGateHint.text = string.Empty;

            SetupPromptText(taskId, customPrompt, isDistance, isDepthJnd, isHorizon,
                isSizeBias, isRoughness, isColor, isNumerosity, isWeight, isCrowding, isChange);

            // --- 激活/隐藏各 Group ---
            if (distanceGroup != null) distanceGroup.SetActive(usesDistanceGroup);
            if (sizeBiasGroup != null) sizeBiasGroup.SetActive(usesSizeBiasGroup);
            if (roughnessGroup != null) roughnessGroup.SetActive(isRoughness);
            if (colorGroup != null) colorGroup.SetActive(false); // 先关再开，EnsureColorWidgets 后激活
            if (weightGroup != null) weightGroup.SetActive(isWeight);
            if (crowdingGroup != null) crowdingGroup.SetActive(isCrowding);
            if (changeDetectionGroup != null) changeDetectionGroup.SetActive(isChange);

            if (isColor) EnsureColorWidgets();
            if (colorGroup != null) colorGroup.SetActive(isColor);

            // --- 置信度统一 Likert 5 档 ---
            if (confidenceSlider != null)
            {
                confidenceSlider.wholeNumbers = true;
                confidenceSlider.minValue = 1f;
                confidenceSlider.maxValue = 5f;
                confidenceSlider.value = 3f;
                UpdateConfidenceLabel(3f);
            }

            // --- 距离输入（distance_compression / horizon_cue_integration）---
            if (usesDistanceGroup && distanceInput != null)
            {
                distanceInput.text = "10.0";
                distanceInput.contentType = TMP_InputField.ContentType.DecimalNumber;
            }

            // --- 粗糙度 ---
            if (isRoughness)
            {
                if (roughnessSlider != null)
                {
                    roughnessSlider.wholeNumbers = false;
                    roughnessSlider.minValue = 0f;
                    roughnessSlider.maxValue = 1f;
                    roughnessSlider.value = 0.5f;
                    UpdateRoughnessLabel(roughnessSlider.value);
                }
                if (submitButton != null)
                    submitButton.interactable = !_requireHeadMotion || !enableHeadMotionGate;
                ResetHeadMotionGate();
            }

            // --- 颜色恒常调节（环形 RGB slider）---
            if (isColor)
            {
                // 每次试次生成新的随机环形偏移，slider 物理位置与真实 RGB 完全脱钩
                _colorOffsetR = UnityEngine.Random.Range(0, 256);
                _colorOffsetG = UnityEngine.Random.Range(0, 256);
                _colorOffsetB = UnityEngine.Random.Range(0, 256);

                _colorTarget = FindColorTarget();
                var startColor = _colorTarget != null ? _colorTarget.CurrentColor : new Color(0.5f, 0.5f, 0.5f);
                SetColorSliders(startColor);
                UpdateColorPreviewAndTarget();
            }

            // --- A/B Toggle（size bias / numerosity / depth_jnd）---
            if (usesSizeBiasGroup)
            {
                SetupABToggleLabels(isDepthJnd, isNumerosity, isSizeBias);
                bool showEqual = isNumerosity;
                if (optionEqualToggle != null) optionEqualToggle.gameObject.SetActive(showEqual);
                if (optionAToggle != null) optionAToggle.isOn = true;
                if (optionBToggle != null) optionBToggle.isOn = false;
                if (optionEqualToggle != null) optionEqualToggle.isOn = false;
            }

            // --- Visual Weight Judgment ---
            if (isWeight)
            {
                EnsureWeightWidgets();
                if (weightAToggle != null) weightAToggle.isOn = true;
                if (weightBToggle != null) weightBToggle.isOn = false;
                if (weightEqualToggle != null) weightEqualToggle.isOn = false;
                if (basisSizeToggle != null) basisSizeToggle.isOn = false;
                if (basisMaterialToggle != null) basisMaterialToggle.isOn = false;
                if (basisLightnessToggle != null) basisLightnessToggle.isOn = false;
                if (basisOtherToggle != null) basisOtherToggle.isOn = false;
                if (cueAppearanceRatioInput != null) cueAppearanceRatioInput.text = "34";
                if (cueSizeRatioInput != null) cueSizeRatioInput.text = "33";
                if (cueLightingRatioInput != null) cueLightingRatioInput.text = "33";
                if (cueRatioHintText != null) cueRatioHintText.text = "Cue ratio (appearance:size:lighting) must sum to 100.";
            }

            // --- Visual Crowding ---
            if (isCrowding)
            {
                EnsureCrowdingWidgets();
                if (letterInput != null)
                {
                    letterInput.text = "";
                    letterInput.characterLimit = 1;
                    letterInput.contentType = TMP_InputField.ContentType.Standard;
                }
            }

            // --- Change Detection ---
            if (isChange)
            {
                EnsureChangeDetectionWidgets();
                if (changedYesToggle != null) changedYesToggle.isOn = false;
                if (changedNoToggle != null) changedNoToggle.isOn = true;
                if (changeTypeSubGroup != null) changeTypeSubGroup.SetActive(false);
                if (changeAppearToggle != null) changeAppearToggle.isOn = true;
            }

            if (submitButton != null && !isRoughness)
                submitButton.interactable = true;
        }

        private void SetupPromptText(string taskId, string customPrompt,
            bool isDistance, bool isDepthJnd, bool isHorizon,
            bool isSizeBias, bool isRoughness, bool isColor,
            bool isNumerosity, bool isWeight, bool isCrowding, bool isChange)
        {
            if (taskPromptText == null) return;

            bool isAnchor = _currentTrialSpec != null && _currentTrialSpec.isAnchor;
            float trueDistance = _currentTrialSpec != null ? _currentTrialSpec.trueDistanceM : 0f;
            bool forceAnchorCalibrationTip = isAnchor && (isDistance || isHorizon);
            if (!string.IsNullOrWhiteSpace(customPrompt) && !forceAnchorCalibrationTip)
            {
                taskPromptText.text = customPrompt;
                return;
            }

            if (!string.IsNullOrWhiteSpace(customPrompt) && forceAnchorCalibrationTip)
            {
                string calibration = isDistance
                    ? $"\n\n[Calibration] True distance = {trueDistance:F1} m.\n【校准试次】目标真实距离为 {trueDistance:F1} 米。"
                    : $"\n\n[Calibration] Red sphere true distance = {trueDistance:F1} m.\n【校准试次】红球真实距离为 {trueDistance:F1} 米。";
                taskPromptText.text = customPrompt.TrimEnd() + calibration;
                return;
            }

            // 中文 + 英文双语提示，避免 PICO build 字体未 baked 中文时无法阅读
            if (isDistance)
            {
                if (isAnchor)
                    taskPromptText.text = $"[Calibration] True distance = {trueDistance:F1} m. Use it to calibrate your sense, then enter your estimate.\n【校准试次】目标真实距离为 {trueDistance:F1} 米。请据此校准您的距离感，在下方输入您估计的距离，并设置置信度。";
                else
                    taskPromptText.text = "Estimate distance to the object in meters. Set confidence (1=guess, 5=sure).\n请观察前方目标物体，估计距离（米），并设置置信度。";
            }
            else if (isDepthJnd)
            {
                taskPromptText.text = "Which sphere is closer to you, A (Left) or B (Right)? Set confidence.\n前方左右两个球，请判断哪个更近，并设置置信度。";
            }
            else if (isHorizon)
            {
                if (isAnchor)
                    taskPromptText.text = $"[Calibration] Red sphere true distance = {trueDistance:F1} m.\n【校准试次】红球真实距离为 {trueDistance:F1} 米。";
                else
                    taskPromptText.text = "Estimate distance to the red sphere in meters. Set confidence.\n请估计红球距离（米），并设置置信度。";
            }
            else if (isSizeBias)
            {
                taskPromptText.text = "Which object looks larger, A (Left) or B (Right)? Set confidence.\n哪个看起来更大？A(左) 或 B(右)。";
            }
            else if (isRoughness)
            {
                taskPromptText.text = "Estimate roughness (0=mirror, 1=fully matte). Set confidence.\n估计金属球粗糙度（0=镜面，1=哑光），并设置置信度。";
                if (_requireHeadMotion)
                    taskPromptText.text += "\nMove your head left/right to observe specular changes before submitting.\n本条件要求左右晃头观察高光变化后再提交。";
            }
            else if (isColor)
            {
                taskPromptText.text = "Adjust R/G/B sliders so the sphere looks neutral gray. Then submit.\n请调节 R/G/B 至球体看起来为中性灰色后提交。";
            }
            else if (isNumerosity)
            {
                taskPromptText.text = "Which side had more dots? Left / Right / Equal. Set confidence.\n哪一侧点更多？左 / 右 / 相等。";
            }
            else if (isWeight)
            {
                taskPromptText.text = "Which cube looks heavier, A(L)/B(R)/Equal? Check basis and input cue ratio appearance:size:lighting (sum=100).\n哪个立方体看起来更重？A(左)/B(右)/相等。请勾选依据并输入外观:大小:光影占比（总和=100）。";
            }
            else if (isCrowding)
            {
                taskPromptText.text = "Recall the target letter (the middle one). Enter one uppercase letter.\n回忆目标字母（最中间），输入一个大写英文字母。";
            }
            else if (isChange)
            {
                taskPromptText.text = "Did the scene change between A and B? If yes, pick category (appearance/disappearance/movement/replacement).\n画面A→画面B 是否发生变化？若有，选择类型（出现/消失/移动/替换）。";
            }
            else
            {
                taskPromptText.text = "Complete the input and set confidence.\n请完成输入并设置置信度。";
            }
        }

        private void SetupABToggleLabels(bool isDepthJnd, bool isNumerosity, bool isSizeBias)
        {
            var labelA = optionAToggle?.GetComponentInChildren<TMP_Text>();
            var labelB = optionBToggle?.GetComponentInChildren<TMP_Text>();
            var labelEq = optionEqualToggle?.GetComponentInChildren<TMP_Text>();

            // 同时给中文与英文，确保 PICO 字体未 baked 中文时仍能识别选项
            if (isDepthJnd)
            {
                if (labelA != null) labelA.text = "A (Left) closer / A(左)更近";
                if (labelB != null) labelB.text = "B (Right) closer / B(右)更近";
            }
            else if (isNumerosity)
            {
                if (labelA != null) labelA.text = "Left more / 左侧更多";
                if (labelB != null) labelB.text = "Right more / 右侧更多";
                if (labelEq != null) labelEq.text = "Equal / 相等";
            }
            else if (isSizeBias)
            {
                if (labelA != null) labelA.text = "A larger / A 更大";
                if (labelB != null) labelB.text = "B larger / B 更大";
            }
        }

        private string GetTaskDisplayName(string taskId)
        {
            switch (taskId?.ToLowerInvariant())
            {
                case "distance_compression": return "Distance / 距离压缩";
                case "depth_jnd_staircase": return "Depth JND / 深度JND";
                case "horizon_cue_integration": return "Horizon Cue / 地平线";
                case "color_constancy_adjustment": return "Color Constancy / 颜色恒常";
                case "visual_weight_judgment": return "Weight Judgment / 视觉重量";
                case "visual_crowding": return "Visual Crowding / 视觉拥挤";
                case "numerosity_comparison": return "Numerosity / 数量比较";
                case "change_detection": return "Change Detection / 变化检测";
                default: return taskId ?? "Unknown";
            }
        }

        #endregion

        #region Show / Hide / Update

        private void ShowDialog()
        {
            if (dialogRoot != null) dialogRoot.SetActive(true);
            if (backdrop != null) backdrop.SetActive(true);

            TryRepositionDialogAwayFromCenter();

            if (alwaysOnTop) ForceUIRenderQueue();

            if (autoFocusInput)
            {
                if (distanceGroup != null && distanceGroup.activeSelf && distanceInput != null)
                {
                    distanceInput.Select();
                    distanceInput.ActivateInputField();
                }
                else if (crowdingGroup != null && crowdingGroup.activeSelf && letterInput != null)
                {
                    letterInput.Select();
                    letterInput.ActivateInputField();
                }
                else if (sizeBiasGroup != null && sizeBiasGroup.activeSelf && optionAToggle != null)
                {
                    optionAToggle.Select();
                }
            }
        }

        private void Update()
        {
            if (!_awaitingInput) return;

            if (followHeadWhileAwaitingInput)
            {
                TryRepositionDialogAwayFromCenter();
            }

            if (roughnessGroup != null && roughnessGroup.activeSelf)
            {
                if (roughnessSlider != null)
                    UpdateRoughnessLabel(roughnessSlider.value);

                if (!_requireHeadMotion || !enableHeadMotionGate)
                {
                    if (submitButton != null) submitButton.interactable = true;
                    if (motionGateHint != null) motionGateHint.text = string.Empty;
                    return;
                }

                var cam = _canvas != null && _canvas.worldCamera != null ? _canvas.worldCamera : Camera.main;
                if (cam == null) return;

                float yaw = cam.transform.eulerAngles.y;
                if (!_yawInit)
                {
                    _yawInit = true;
                    _lastYawDeg = yaw;
                    _unwrappedYawDeg = 0f;
                    _minYawDeg = 0f;
                    _maxYawDeg = 0f;
                }
                else
                {
                    var delta = Mathf.DeltaAngle(_lastYawDeg, yaw);
                    _unwrappedYawDeg += delta;
                    _minYawDeg = Mathf.Min(_minYawDeg, _unwrappedYawDeg);
                    _maxYawDeg = Mathf.Max(_maxYawDeg, _unwrappedYawDeg);
                    _lastYawDeg = yaw;
                }

                float range = _maxYawDeg - _minYawDeg;
                bool ok = range >= Mathf.Max(1f, requiredYawRangeDeg);
                if (submitButton != null) submitButton.interactable = ok;
                if (motionGateHint != null)
                {
                    motionGateHint.text = ok
                        ? "头动门控已达标，可以提交。"
                        : $"请左右晃头观察高光变化（当前≈{range:0}° / 需≥{requiredYawRangeDeg:0}°）";
                }
            }

            // change detection: 联动变化类型子面板
            if (changeDetectionGroup != null && changeDetectionGroup.activeSelf)
            {
                bool showTypes = changedYesToggle != null && changedYesToggle.isOn;
                if (changeTypeSubGroup != null && changeTypeSubGroup.activeSelf != showTypes)
                    changeTypeSubGroup.SetActive(showTypes);
            }
        }

        private void HideDialog()
        {
            if (dialogRoot != null) dialogRoot.SetActive(false);
            if (backdrop != null) backdrop.SetActive(false);

            if (distanceGroup != null) distanceGroup.SetActive(false);
            if (sizeBiasGroup != null) sizeBiasGroup.SetActive(false);
            if (roughnessGroup != null) roughnessGroup.SetActive(false);
            if (colorGroup != null) colorGroup.SetActive(false);
            if (weightGroup != null) weightGroup.SetActive(false);
            if (crowdingGroup != null) crowdingGroup.SetActive(false);
            if (changeDetectionGroup != null) changeDetectionGroup.SetActive(false);
        }

        #endregion

        private void TryRepositionDialogAwayFromCenter()
        {
            if (!avoidCenterOcclusion) return;

            var cam = ResolveUiCamera();
            if (cam == null) return;

            var offsets = new[]
            {
                preferredLocalOffset,
                preferredLocalOffset + new Vector3(-horizontalNudge, 0f, 0f),
                preferredLocalOffset + new Vector3(horizontalNudge, 0f, 0f),
                preferredLocalOffset + new Vector3(0f, -verticalNudge, 0f)
            };

            for (int i = 0; i < offsets.Length; i++)
            {
                ApplyWorldSpaceOffset(cam, offsets[i]);
                if (!IsDialogOverlappingCenter(cam))
                {
                    return;
                }
            }
        }

        private Camera ResolveUiCamera()
        {
            if (_canvas != null && _canvas.worldCamera != null) return _canvas.worldCamera;
            return Camera.main;
        }

        private void ApplyWorldSpaceOffset(Camera cam, Vector3 localOffset)
        {
            var t = transform;
            if (t.parent == cam.transform)
            {
                t.localPosition = localOffset;
                t.localRotation = Quaternion.identity;
                return;
            }

            t.position = cam.transform.TransformPoint(localOffset);
            t.rotation = Quaternion.LookRotation(cam.transform.forward, Vector3.up);
        }

        private bool IsDialogOverlappingCenter(Camera cam)
        {
            var panel = dialogRoot != null ? dialogRoot.GetComponent<RectTransform>() : GetComponent<RectTransform>();
            if (panel == null || cam == null) return false;

            var corners = new Vector3[4];
            panel.GetWorldCorners(corners);

            float minX = 1f;
            float minY = 1f;
            float maxX = 0f;
            float maxY = 0f;
            bool hasVisibleCorner = false;
            for (int i = 0; i < corners.Length; i++)
            {
                var vp = cam.WorldToViewportPoint(corners[i]);
                if (vp.z <= 0f) continue;
                hasVisibleCorner = true;
                minX = Mathf.Min(minX, vp.x);
                minY = Mathf.Min(minY, vp.y);
                maxX = Mathf.Max(maxX, vp.x);
                maxY = Mathf.Max(maxY, vp.y);
            }

            if (!hasVisibleCorner) return false;
            var panelRect = Rect.MinMaxRect(minX, minY, maxX, maxY);
            return panelRect.Overlaps(centerBlockedViewport);
        }

        #region UI Events

        private void HookUIEvents(bool bind)
        {
            if (bind)
            {
                if (confidenceSlider != null) confidenceSlider.onValueChanged.AddListener(UpdateConfidenceLabel);
                if (roughnessSlider != null) roughnessSlider.onValueChanged.AddListener(UpdateRoughnessLabel);
                if (colorRSlider != null) colorRSlider.onValueChanged.AddListener(OnColorSliderChanged);
                if (colorGSlider != null) colorGSlider.onValueChanged.AddListener(OnColorSliderChanged);
                if (colorBSlider != null) colorBSlider.onValueChanged.AddListener(OnColorSliderChanged);
                if (submitButton != null) submitButton.onClick.AddListener(SubmitCurrent);
                if (skipButton != null) skipButton.onClick.AddListener(SkipCurrent);
            }
            else
            {
                if (confidenceSlider != null) confidenceSlider.onValueChanged.RemoveListener(UpdateConfidenceLabel);
                if (roughnessSlider != null) roughnessSlider.onValueChanged.RemoveListener(UpdateRoughnessLabel);
                if (colorRSlider != null) colorRSlider.onValueChanged.RemoveListener(OnColorSliderChanged);
                if (colorGSlider != null) colorGSlider.onValueChanged.RemoveListener(OnColorSliderChanged);
                if (colorBSlider != null) colorBSlider.onValueChanged.RemoveListener(OnColorSliderChanged);
                if (submitButton != null) submitButton.onClick.RemoveListener(SubmitCurrent);
                if (skipButton != null) skipButton.onClick.RemoveListener(SkipCurrent);
            }
        }

        private void UpdateConfidenceLabel(float value)
        {
            if (confidenceValueText == null) return;
            int level = Mathf.Clamp(Mathf.RoundToInt(value), 1, 5);
            var label = ConfidenceLabels[level - 1];
            confidenceValueText.text = $"Confidence {label}";
        }

        private void UpdateRoughnessLabel(float value)
        {
            if (roughnessValueText != null)
                roughnessValueText.text = $"粗糙度: {value:F2}";
        }

        private void OnColorSliderChanged(float _)
        {
            UpdateColorValueTexts();
            UpdateColorPreviewAndTarget();
        }

        #endregion

        #region Submit

        private void SubmitCurrent()
        {
            if (!_awaitingInput || eventBus == null)
            {
                if (errorHint != null) errorHint.text = "No active trial.";
                return;
            }

            float confidence = confidenceSlider != null
                ? Mathf.Clamp(Mathf.RoundToInt(confidenceSlider.value), 1, 5) / 5f
                : 0.6f;

            long reactionMs = 0;
            try { reactionMs = (long)Mathf.Max(0f, (Time.realtimeSinceStartup - _awaitingInputSinceRealtime) * 1000f); }
            catch { }

            // --- distance_compression / horizon_cue_integration ---
            if (distanceGroup != null && distanceGroup.activeSelf)
            {
                if (distanceInput != null && !float.TryParse(distanceInput.text, out float distance))
                {
                    if (errorHint != null) errorHint.text = "Please enter a valid distance number.";
                    return;
                }
                else
                {
                    float dist = distanceInput != null ? float.Parse(distanceInput.text) : 0f;
                    PublishDistance(dist, confidence, reactionMs);
                }
            }
            // --- semantic_size_bias / numerosity_comparison / depth_jnd_staircase ---
            else if (sizeBiasGroup != null && sizeBiasGroup.activeSelf)
            {
                if (Eq(_taskId, "numerosity_comparison"))
                {
                    string moreSide = "left";
                    if (optionBToggle != null && optionBToggle.isOn) moreSide = "right";
                    else if (optionEqualToggle != null && optionEqualToggle.isOn) moreSide = "equal";
                    PublishNumerosity(moreSide, confidence, reactionMs);
                }
                else if (Eq(_taskId, "depth_jnd_staircase"))
                {
                    string closer = (optionAToggle != null && optionAToggle.isOn) ? "A" : "B";
                    PublishDepthJnd(closer, confidence, reactionMs);
                }
                else
                {
                    string larger = (optionAToggle != null && optionAToggle.isOn) ? "A" : "B";
                    PublishSize(larger, confidence, reactionMs);
                }
            }
            // --- material_roughness ---
            else if (roughnessGroup != null && roughnessGroup.activeSelf)
            {
                if (_requireHeadMotion && enableHeadMotionGate && submitButton != null && !submitButton.interactable)
                {
                    if (errorHint != null) errorHint.text = "Please move your head left/right to observe specular changes first.";
                    return;
                }
                if (roughnessSlider == null)
                {
                    if (errorHint != null) errorHint.text = "Roughness Slider 未绑定。";
                    return;
                }
                PublishRoughness(Mathf.Clamp01(roughnessSlider.value), confidence);
            }
            // --- color_constancy_adjustment ---
            else if (colorGroup != null && colorGroup.activeSelf)
            {
                if (colorRSlider == null || colorGSlider == null || colorBSlider == null)
                {
                    if (errorHint != null) errorHint.text = "RGB Slider 未绑定。";
                    return;
                }
                PublishColor(
                    SliderToReal(colorRSlider.value, _colorOffsetR),
                    SliderToReal(colorGSlider.value, _colorOffsetG),
                    SliderToReal(colorBSlider.value, _colorOffsetB),
                    confidence);
            }
            // --- visual_weight_judgment ---
            else if (weightGroup != null && weightGroup.activeSelf)
            {
                string heavier = "A";
                if (weightBToggle != null && weightBToggle.isOn) heavier = "B";
                else if (weightEqualToggle != null && weightEqualToggle.isOn) heavier = "equal";

                var basis = new List<string>();
                if (basisSizeToggle != null && basisSizeToggle.isOn) basis.Add("size");
                if (basisMaterialToggle != null && basisMaterialToggle.isOn) basis.Add("material");
                if (basisLightnessToggle != null && basisLightnessToggle.isOn) basis.Add("lightness");
                if (basisOtherToggle != null && basisOtherToggle.isOn) basis.Add("other");
                if (basis.Count == 0) basis.Add("unknown");

                if (!TryReadWeightCueRatios(out var appearanceRatio, out var sizeRatio, out var lightingRatio, out var ratioError))
                {
                    if (errorHint != null) errorHint.text = ratioError;
                    return;
                }

                PublishWeight(heavier, confidence, reactionMs, basis.ToArray(), appearanceRatio, sizeRatio, lightingRatio);
            }
            // --- visual_crowding ---
            else if (crowdingGroup != null && crowdingGroup.activeSelf)
            {
                string letter = letterInput != null ? letterInput.text.Trim().ToUpperInvariant() : "";
                if (string.IsNullOrEmpty(letter) || letter.Length != 1 || !char.IsLetter(letter[0]))
                {
                    if (errorHint != null) errorHint.text = "Please enter a single letter (A-Z).";
                    return;
                }
                PublishLetter(letter, confidence, reactionMs);
            }
            // --- change_detection ---
            else if (changeDetectionGroup != null && changeDetectionGroup.activeSelf)
            {
                bool changed = changedYesToggle != null && changedYesToggle.isOn;
                string category = "none";
                if (changed)
                {
                    if (changeAppearToggle != null && changeAppearToggle.isOn) category = "appearance";
                    else if (changeDisappearToggle != null && changeDisappearToggle.isOn) category = "disappearance";
                    else if (changeMoveToggle != null && changeMoveToggle.isOn) category = "movement";
                    else if (changeReplaceToggle != null && changeReplaceToggle.isOn) category = "replacement";
                }
                PublishChangeDetection(changed, category, confidence, reactionMs);
            }
            else
            {
                if (errorHint != null) errorHint.text = "No input panel for current task.";
                return;
            }

            _awaitingInput = false;
            HideDialog();
        }

        private void SkipCurrent()
        {
            if (!_awaitingInput || eventBus == null) return;

            var data = new InferenceReceivedEventData
            {
                requestId = "human_skip_" + Guid.NewGuid().ToString("N"),
                taskId = _taskId,
                trialId = _trialId,
                timestamp = DateTime.UtcNow,
                providerId = "human_skip",
                response = new LLMResponse
                {
                    taskId = _taskId, trialId = _trialId,
                    providerId = "human_skip", type = "inference",
                    confidence = 0f, latencyMs = 0, answer = null
                }
            };

            try { eventBus.InferenceReceived?.Publish(data); } catch { }
            _awaitingInput = false;
            HideDialog();
        }

        private bool TryReadWeightCueRatios(out int appearanceRatio, out int sizeRatio, out int lightingRatio, out string error)
        {
            appearanceRatio = 0;
            sizeRatio = 0;
            lightingRatio = 0;
            error = null;

            bool hasInputs = cueAppearanceRatioInput != null && cueSizeRatioInput != null && cueLightingRatioInput != null;
            if (!hasInputs)
            {
                // Backward compatibility: when old prefab is missing ratio inputs, use default equal weighting.
                appearanceRatio = 34;
                sizeRatio = 33;
                lightingRatio = 33;
                return true;
            }

            if (!int.TryParse(cueAppearanceRatioInput.text, out appearanceRatio) ||
                !int.TryParse(cueSizeRatioInput.text, out sizeRatio) ||
                !int.TryParse(cueLightingRatioInput.text, out lightingRatio))
            {
                error = "线索占比请输入非负整数（appearance/size/lighting）。";
                return false;
            }

            if (appearanceRatio < 0 || sizeRatio < 0 || lightingRatio < 0)
            {
                error = "线索占比不能为负数。";
                return false;
            }

            int sum = appearanceRatio + sizeRatio + lightingRatio;
            if (sum != 100)
            {
                error = $"线索占比总和必须为100（当前 {sum}）。";
                return false;
            }

            return true;
        }

        #endregion

        #region Publish Helpers

        private void PublishDistance(float distance, float confidence, long reactionMs)
        {
            Publish(new LLMResponse
            {
                type = "inference", taskId = _taskId, trialId = _trialId,
                providerId = "human", confidence = confidence, latencyMs = reactionMs,
                answer = new DistanceAnswer { distance_m = distance, confidence = confidence }
            });
        }

        private void PublishSize(string larger, float confidence, long reactionMs)
        {
            Publish(new LLMResponse
            {
                type = "inference", taskId = _taskId, trialId = _trialId,
                providerId = "human", confidence = confidence, latencyMs = reactionMs,
                answer = new SizeAnswer { larger = larger, confidence = confidence }
            });
        }

        private void PublishDepthJnd(string closer, float confidence, long reactionMs)
        {
            Publish(new LLMResponse
            {
                type = "inference", taskId = _taskId, trialId = _trialId,
                providerId = "human", confidence = confidence, latencyMs = reactionMs,
                answer = new DepthAnswer { closer = closer, confidence = confidence }
            });
        }

        private void PublishRoughness(float roughness, float confidence)
        {
            Publish(new LLMResponse
            {
                type = "inference", taskId = _taskId, trialId = _trialId,
                providerId = "human", confidence = confidence, latencyMs = 0,
                answer = new RoughnessAnswer { roughness = roughness, confidence = confidence }
            });
        }

        private void PublishColor(int r, int g, int b, float confidence)
        {
            Publish(new LLMResponse
            {
                type = "inference", taskId = _taskId, trialId = _trialId,
                providerId = "human", confidence = confidence, latencyMs = 0,
                answer = new ColorAnswer
                {
                    color_name = "gray",
                    rgb = new[] { r, g, b },
                    confidence = confidence,
                    offset_r = _colorOffsetR,
                    offset_g = _colorOffsetG,
                    offset_b = _colorOffsetB
                }
            });
        }

        private void PublishNumerosity(string moreSide, float confidence, long reactionMs)
        {
            Publish(new LLMResponse
            {
                type = "inference", taskId = _taskId, trialId = _trialId,
                providerId = "human", confidence = confidence, latencyMs = reactionMs,
                answer = new NumerosityAnswer { more_side = moreSide, confidence = confidence }
            });
        }

        private void PublishWeight(string heavier, float confidence, long reactionMs, string[] basis, int cueAppearanceRatio, int cueSizeRatio, int cueLightingRatio)
        {
            Publish(new LLMResponse
            {
                type = "inference", taskId = _taskId, trialId = _trialId,
                providerId = "human", confidence = confidence, latencyMs = reactionMs,
                answer = new WeightAnswer
                {
                    heavier = heavier,
                    confidence = confidence,
                    judgment_basis = basis,
                    cue_ratio_appearance = cueAppearanceRatio,
                    cue_ratio_size = cueSizeRatio,
                    cue_ratio_lighting = cueLightingRatio
                }
            });
        }

        private void PublishLetter(string letter, float confidence, long reactionMs)
        {
            Publish(new LLMResponse
            {
                type = "inference", taskId = _taskId, trialId = _trialId,
                providerId = "human", confidence = confidence, latencyMs = reactionMs,
                answer = new LetterAnswer { letter = letter, confidence = confidence }
            });
        }

        private void PublishChangeDetection(bool changed, string category, float confidence, long reactionMs)
        {
            Publish(new LLMResponse
            {
                type = "inference", taskId = _taskId, trialId = _trialId,
                providerId = "human", confidence = confidence, latencyMs = reactionMs,
                answer = new ChangeDetectionAnswer { changed = changed, category = category, confidence = confidence }
            });
        }

        private void Publish(LLMResponse response)
        {
            var data = new InferenceReceivedEventData
            {
                requestId = "human_" + Guid.NewGuid().ToString("N"),
                taskId = response.taskId,
                trialId = response.trialId,
                timestamp = DateTime.UtcNow,
                providerId = response.providerId,
                response = response
            };
            try { eventBus?.InferenceReceived?.Publish(data); } catch { }
        }

        #endregion

        #region Color Helpers (Ring-mapped RGB)

        // 环形映射：slider 物理值 → 真实 RGB = (sliderValue + offset) % 256
        // 反向：真实 RGB → slider 物理值 = (realValue - offset + 256) % 256
        private int SliderToReal(float sliderVal, int offset) => (Mathf.RoundToInt(sliderVal) + offset) % 256;
        private int RealToSlider(int realVal, int offset) => (realVal - offset + 256) % 256;

        private void SetColorSliders(Color color)
        {
            int realR = Mathf.RoundToInt(color.r * 255f);
            int realG = Mathf.RoundToInt(color.g * 255f);
            int realB = Mathf.RoundToInt(color.b * 255f);
            if (colorRSlider != null) colorRSlider.value = RealToSlider(realR, _colorOffsetR);
            if (colorGSlider != null) colorGSlider.value = RealToSlider(realG, _colorOffsetG);
            if (colorBSlider != null) colorBSlider.value = RealToSlider(realB, _colorOffsetB);
            UpdateColorValueTexts();
        }

        private void UpdateColorValueTexts()
        {
            if (colorRValueText != null && colorRSlider != null) colorRValueText.text = $"R:{SliderToReal(colorRSlider.value, _colorOffsetR)}";
            if (colorGValueText != null && colorGSlider != null) colorGValueText.text = $"G:{SliderToReal(colorGSlider.value, _colorOffsetG)}";
            if (colorBValueText != null && colorBSlider != null) colorBValueText.text = $"B:{SliderToReal(colorBSlider.value, _colorOffsetB)}";
        }

        private void UpdateColorPreviewAndTarget()
        {
            var color = GetColorFromSliders();
            if (colorPreviewImage != null) colorPreviewImage.color = color;
            if (_colorTarget == null) _colorTarget = FindColorTarget();
            if (_colorTarget != null) _colorTarget.SetColor(color);
        }

        private Color GetColorFromSliders()
        {
            float r = colorRSlider != null ? SliderToReal(colorRSlider.value, _colorOffsetR) / 255f : 0.5f;
            float g = colorGSlider != null ? SliderToReal(colorGSlider.value, _colorOffsetG) / 255f : 0.5f;
            float b = colorBSlider != null ? SliderToReal(colorBSlider.value, _colorOffsetB) / 255f : 0.5f;
            return new Color(r, g, b, 1f);
        }

        private ColorAdjustableTarget FindColorTarget() => FindObjectOfType<ColorAdjustableTarget>();

        #endregion

        #region Motion Gate

        private void ResetHeadMotionGate()
        {
            _yawInit = false;
            _lastYawDeg = 0f;
            _unwrappedYawDeg = 0f;
            _minYawDeg = 0f;
            _maxYawDeg = 0f;
        }

        #endregion

        #region Runtime Fallback Widget Creation

        /// <summary>
        /// 在 prefab 字段未绑定时（旧版 prefab），运行时补齐核心控件：
        /// confidenceSlider、confidenceValueText、optionEqualToggle、errorHint、trialLabel。
        /// </summary>
        private void EnsureCommonWidgets()
        {
            var root = dialogRoot != null ? dialogRoot.transform : transform;

            // confidenceSlider：在 dialogRoot 顶部固定一行 5 档量表
            if (confidenceSlider == null)
            {
                Slider sliderTemplate = GetComponentInChildren<Slider>(true);
                TMP_Text textTemplate = taskLabel != null ? taskLabel : GetComponentInChildren<TMP_Text>(true);
                if (sliderTemplate != null)
                {
                    var row = new GameObject("ConfidenceRow", typeof(RectTransform));
                    row.transform.SetParent(root, false);
                    var rt = row.GetComponent<RectTransform>();
                    rt.anchorMin = new Vector2(0.05f, 0.86f);
                    rt.anchorMax = new Vector2(0.95f, 0.95f);
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                    var h = row.AddComponent<HorizontalLayoutGroup>();
                    h.childAlignment = TextAnchor.MiddleLeft;
                    h.childControlWidth = true;
                    h.childForceExpandWidth = true;
                    h.spacing = 6f;

                    var sliderObj = Instantiate(sliderTemplate.gameObject, row.transform);
                    sliderObj.name = "ConfidenceSlider";
                    sliderObj.SetActive(true);
                    confidenceSlider = sliderObj.GetComponent<Slider>();
                    if (confidenceSlider != null)
                    {
                        confidenceSlider.onValueChanged.RemoveAllListeners();
                        confidenceSlider.onValueChanged.AddListener(UpdateConfidenceLabel);
                    }
                    var sliderLE = sliderObj.GetComponent<LayoutElement>() ?? sliderObj.AddComponent<LayoutElement>();
                    sliderLE.flexibleWidth = 1f;

                    if (textTemplate != null)
                    {
                        var valueObj = Instantiate(textTemplate.gameObject, row.transform);
                        valueObj.name = "ConfidenceValueText";
                        confidenceValueText = valueObj.GetComponent<TMP_Text>();
                        if (confidenceValueText != null)
                        {
                            confidenceValueText.text = "Confidence 3/5 中度自信";
                            confidenceValueText.raycastTarget = false;
                        }
                        var valueLE = valueObj.GetComponent<LayoutElement>() ?? valueObj.AddComponent<LayoutElement>();
                        valueLE.preferredWidth = 200f;
                    }

                    Debug.Log("[WSHumanInputDialog] Fallback created confidenceSlider + label.");
                }
            }

            // optionEqualToggle：在 sizeBiasGroup 内补"相等"选项（若 group 已绑定但缺第三个 toggle）
            if (optionEqualToggle == null && sizeBiasGroup != null && optionAToggle != null)
            {
                Toggle toggleTemplate = optionAToggle;
                var equalObj = Instantiate(toggleTemplate.gameObject, sizeBiasGroup.transform);
                equalObj.name = "OptionEqualToggle";
                equalObj.SetActive(true);
                optionEqualToggle = equalObj.GetComponent<Toggle>();
                if (optionEqualToggle != null)
                {
                    optionEqualToggle.onValueChanged.RemoveAllListeners();
                    optionEqualToggle.isOn = false;
                    optionEqualToggle.group = optionAToggle.group;
                }
                var equalLabel = equalObj.GetComponentInChildren<TMP_Text>();
                if (equalLabel != null) equalLabel.text = "Equal";
                Debug.Log("[WSHumanInputDialog] Fallback created optionEqualToggle.");
            }
        }

        private void EnsureColorWidgets()
        {
            if (colorGroup != null && colorRSlider != null && colorGSlider != null && colorBSlider != null)
                return;

            var root = dialogRoot != null ? dialogRoot.transform : transform;

            if (colorGroup == null)
            {
                colorGroup = new GameObject("ColorConstancy", typeof(RectTransform));
                colorGroup.transform.SetParent(root, false);
                var rt = colorGroup.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.05f, 0.05f);
                rt.anchorMax = new Vector2(0.95f, 0.45f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                var bg = colorGroup.AddComponent<Image>();
                bg.color = new Color(0f, 0f, 0f, 0.25f);
                var layout = colorGroup.AddComponent<VerticalLayoutGroup>();
                layout.childControlHeight = true;
                layout.childForceExpandHeight = false;
                layout.childControlWidth = true;
                layout.childForceExpandWidth = true;
                layout.spacing = 6f;
                layout.padding = new RectOffset(8, 8, 8, 8);
            }

            if (colorPreviewImage == null)
            {
                var preview = new GameObject("ColorPreview", typeof(RectTransform), typeof(Image));
                preview.transform.SetParent(colorGroup.transform, false);
                colorPreviewImage = preview.GetComponent<Image>();
                colorPreviewImage.color = new Color(0.5f, 0.5f, 0.5f, 1f);
                var le = preview.AddComponent<LayoutElement>();
                le.preferredHeight = 18f;
            }

            TMP_Text textTemplate = taskLabel != null ? taskLabel : GetComponentInChildren<TMP_Text>(true);
            Slider sliderTemplate = colorRSlider ?? confidenceSlider ?? GetComponentInChildren<Slider>(true);
            if (sliderTemplate == null || textTemplate == null) return;

            if (colorRSlider == null || colorRValueText == null) CreateColorRow("R", textTemplate, sliderTemplate, out colorRSlider, out colorRValueText);
            if (colorGSlider == null || colorGValueText == null) CreateColorRow("G", textTemplate, sliderTemplate, out colorGSlider, out colorGValueText);
            if (colorBSlider == null || colorBValueText == null) CreateColorRow("B", textTemplate, sliderTemplate, out colorBSlider, out colorBValueText);

            HookUIEvents(false);
            HookUIEvents(true);
        }

        private void EnsureWeightWidgets()
        {
            if (weightGroup != null && weightAToggle != null && weightBToggle != null
                && weightEqualToggle != null && basisSizeToggle != null)
                return;

            var root = dialogRoot != null ? dialogRoot.transform : transform;
            TMP_Text textTemplate = taskLabel != null ? taskLabel : GetComponentInChildren<TMP_Text>(true);
            Toggle toggleTemplate = optionAToggle ?? GetComponentInChildren<Toggle>(true);
            if (textTemplate == null || toggleTemplate == null) return;

            if (weightGroup == null)
            {
                weightGroup = CreateGroupContainer(root, "WeightJudgment");
            }

            if (weightToggleGroup == null) weightToggleGroup = weightGroup.GetComponent<ToggleGroup>() ?? weightGroup.AddComponent<ToggleGroup>();
            weightToggleGroup.allowSwitchOff = false;

            // 注意：fallback 创建的 Toggle 文字使用英文 ASCII，避免 PICO 上字体未 baked 中文导致豆腐
            if (weightAToggle == null) weightAToggle = CreateToggleFromTemplate(toggleTemplate, weightGroup.transform, "A (Left) heavier", weightToggleGroup);
            if (weightBToggle == null) weightBToggle = CreateToggleFromTemplate(toggleTemplate, weightGroup.transform, "B (Right) heavier", weightToggleGroup);
            if (weightEqualToggle == null) weightEqualToggle = CreateToggleFromTemplate(toggleTemplate, weightGroup.transform, "Equal", weightToggleGroup);

            if (basisSizeToggle == null) basisSizeToggle = CreateToggleFromTemplate(toggleTemplate, weightGroup.transform, "Basis: Size", null);
            if (basisMaterialToggle == null) basisMaterialToggle = CreateToggleFromTemplate(toggleTemplate, weightGroup.transform, "Basis: Material", null);
            if (basisLightnessToggle == null) basisLightnessToggle = CreateToggleFromTemplate(toggleTemplate, weightGroup.transform, "Basis: Lightness", null);
            if (basisOtherToggle == null) basisOtherToggle = CreateToggleFromTemplate(toggleTemplate, weightGroup.transform, "Basis: Other", null);

            TMP_InputField inputTemplate = distanceInput ?? GetComponentInChildren<TMP_InputField>(true);
            if (inputTemplate != null && textTemplate != null)
            {
                if (cueRatioHintText == null)
                {
                    var hintObj = Instantiate(textTemplate.gameObject, weightGroup.transform);
                    hintObj.name = "CueRatioHintText";
                    cueRatioHintText = hintObj.GetComponent<TMP_Text>();
                    if (cueRatioHintText != null)
                    {
                        cueRatioHintText.text = "Cue ratio appearance:size:lighting = 100";
                        cueRatioHintText.raycastTarget = false;
                    }
                }

                if (cueAppearanceRatioInput == null) cueAppearanceRatioInput = CreateInputFieldFromTemplate(inputTemplate, weightGroup.transform, "AppearanceRatioInput", "34");
                if (cueSizeRatioInput == null) cueSizeRatioInput = CreateInputFieldFromTemplate(inputTemplate, weightGroup.transform, "SizeRatioInput", "33");
                if (cueLightingRatioInput == null) cueLightingRatioInput = CreateInputFieldFromTemplate(inputTemplate, weightGroup.transform, "LightingRatioInput", "33");
            }
            Debug.Log("[WSHumanInputDialog] Fallback created weightGroup widgets.");
        }

        private void EnsureCrowdingWidgets()
        {
            if (crowdingGroup != null && letterInput != null) return;

            var root = dialogRoot != null ? dialogRoot.transform : transform;
            TMP_InputField inputTemplate = distanceInput ?? GetComponentInChildren<TMP_InputField>(true);

            if (crowdingGroup == null)
            {
                crowdingGroup = CreateGroupContainer(root, "VisualCrowding");
            }

            if (letterInput == null && inputTemplate != null)
            {
                var obj = Instantiate(inputTemplate.gameObject, crowdingGroup.transform);
                obj.name = "LetterInput";
                letterInput = obj.GetComponent<TMP_InputField>();
                if (letterInput != null)
                {
                    letterInput.text = "";
                    letterInput.characterLimit = 1;
                    letterInput.contentType = TMP_InputField.ContentType.Standard;
                    var placeholder = letterInput.placeholder as TMP_Text;
                    if (placeholder != null) placeholder.text = "Enter letter";
                }
            }
            Debug.Log("[WSHumanInputDialog] Fallback created crowdingGroup widgets.");
        }

        private void EnsureChangeDetectionWidgets()
        {
            if (changeDetectionGroup != null && changedYesToggle != null && changedNoToggle != null
                && changeAppearToggle != null)
                return;

            var root = dialogRoot != null ? dialogRoot.transform : transform;
            Toggle toggleTemplate = optionAToggle ?? GetComponentInChildren<Toggle>(true);
            if (toggleTemplate == null) return;

            if (changeDetectionGroup == null)
            {
                changeDetectionGroup = CreateGroupContainer(root, "ChangeDetection");
            }

            if (changedToggleGroup == null) changedToggleGroup = changeDetectionGroup.GetComponent<ToggleGroup>() ?? changeDetectionGroup.AddComponent<ToggleGroup>();
            changedToggleGroup.allowSwitchOff = false;

            if (changedYesToggle == null) changedYesToggle = CreateToggleFromTemplate(toggleTemplate, changeDetectionGroup.transform, "Changed", changedToggleGroup);
            if (changedNoToggle == null) changedNoToggle = CreateToggleFromTemplate(toggleTemplate, changeDetectionGroup.transform, "No change", changedToggleGroup);

            if (changeTypeSubGroup == null)
            {
                changeTypeSubGroup = CreateGroupContainer(changeDetectionGroup.transform, "ChangeTypeGroup");
            }

            if (changeTypeToggleGroup == null) changeTypeToggleGroup = changeTypeSubGroup.GetComponent<ToggleGroup>() ?? changeTypeSubGroup.AddComponent<ToggleGroup>();
            changeTypeToggleGroup.allowSwitchOff = false;

            if (changeAppearToggle == null) changeAppearToggle = CreateToggleFromTemplate(toggleTemplate, changeTypeSubGroup.transform, "Appearance", changeTypeToggleGroup);
            if (changeDisappearToggle == null) changeDisappearToggle = CreateToggleFromTemplate(toggleTemplate, changeTypeSubGroup.transform, "Disappearance", changeTypeToggleGroup);
            if (changeMoveToggle == null) changeMoveToggle = CreateToggleFromTemplate(toggleTemplate, changeTypeSubGroup.transform, "Movement", changeTypeToggleGroup);
            if (changeReplaceToggle == null) changeReplaceToggle = CreateToggleFromTemplate(toggleTemplate, changeTypeSubGroup.transform, "Replacement", changeTypeToggleGroup);
            Debug.Log("[WSHumanInputDialog] Fallback created changeDetectionGroup widgets.");
        }

        private GameObject CreateGroupContainer(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.05f, 0.05f);
            rt.anchorMax = new Vector2(0.95f, 0.45f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var bg = go.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.25f);
            var layout = go.AddComponent<VerticalLayoutGroup>();
            layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            layout.childControlWidth = true;
            layout.childForceExpandWidth = true;
            layout.spacing = 4f;
            layout.padding = new RectOffset(6, 6, 6, 6);
            return go;
        }

        private Toggle CreateToggleFromTemplate(Toggle template, Transform parent, string label, ToggleGroup group)
        {
            var obj = Instantiate(template.gameObject, parent);
            obj.name = $"Toggle_{label.Replace(" ", "_")}";
            obj.SetActive(true);
            var toggle = obj.GetComponent<Toggle>();
            if (toggle != null)
            {
                toggle.onValueChanged.RemoveAllListeners();
                toggle.isOn = false;
                toggle.group = group;
            }
            var txt = obj.GetComponentInChildren<TMP_Text>();
            if (txt != null) txt.text = label;
            else
            {
                var legacyText = obj.GetComponentInChildren<Text>();
                if (legacyText != null) legacyText.text = label;
            }
            return toggle;
        }

        private static TMP_InputField CreateInputFieldFromTemplate(TMP_InputField template, Transform parent, string name, string value)
        {
            var obj = Instantiate(template.gameObject, parent);
            obj.name = name;
            obj.SetActive(true);
            var input = obj.GetComponent<TMP_InputField>();
            if (input == null) return null;
            input.contentType = TMP_InputField.ContentType.IntegerNumber;
            input.characterLimit = 3;
            input.text = value;
            return input;
        }

        private void CreateColorRow(string label, TMP_Text textTemplate, Slider sliderTemplate, out Slider slider, out TMP_Text valueText)
        {
            slider = null;
            valueText = null;
            var row = new GameObject($"Row_{label}", typeof(RectTransform));
            row.transform.SetParent(colorGroup.transform, false);
            var h = row.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true;
            h.childForceExpandWidth = true;
            h.spacing = 6f;

            var labelObj = Instantiate(textTemplate.gameObject, row.transform);
            labelObj.name = $"Label_{label}";
            var labelText = labelObj.GetComponent<TMP_Text>();
            if (labelText != null) { labelText.text = label; labelText.fontSize = Mathf.Max(12, labelText.fontSize - 4); labelText.alignment = TextAlignmentOptions.MidlineLeft; labelText.raycastTarget = false; }
            var labelLE = labelObj.GetComponent<LayoutElement>() ?? labelObj.AddComponent<LayoutElement>();
            labelLE.preferredWidth = 24f;

            var sliderObj = Instantiate(sliderTemplate.gameObject, row.transform);
            sliderObj.name = $"Slider_{label}";
            sliderObj.SetActive(true);
            slider = sliderObj.GetComponent<Slider>();
            if (slider != null) { slider.onValueChanged.RemoveAllListeners(); slider.wholeNumbers = true; slider.minValue = 0f; slider.maxValue = 255f; slider.value = 128f; }
            var sliderLE = sliderObj.GetComponent<LayoutElement>() ?? sliderObj.AddComponent<LayoutElement>();
            sliderLE.preferredWidth = 160f; sliderLE.flexibleWidth = 1f;

            var valueObj = Instantiate(textTemplate.gameObject, row.transform);
            valueObj.name = $"Value_{label}";
            valueText = valueObj.GetComponent<TMP_Text>();
            if (valueText != null) { valueText.text = "128"; valueText.fontSize = Mathf.Max(12, valueText.fontSize - 4); valueText.alignment = TextAlignmentOptions.MidlineRight; valueText.raycastTarget = false; }
            var valueLE = valueObj.GetComponent<LayoutElement>() ?? valueObj.AddComponent<LayoutElement>();
            valueLE.preferredWidth = 56f;
        }

        #endregion

        #region Render Queue

        private void ForceUIRenderQueue()
        {
            if (_canvas == null) return;
            var graphics = _canvas.GetComponentsInChildren<UnityEngine.UI.Graphic>(true);
            foreach (var graphic in graphics)
            {
                if (graphic == null) continue;
                if (graphic is TMP_SubMeshUI tmpSubMesh) { SetRenderQueueSafe(tmpSubMesh.sharedMaterial); continue; }
                if (graphic is TMP_Text tmpText) SetRenderQueueSafe(tmpText.fontSharedMaterial);
                try { SetRenderQueueSafe(graphic.material); } catch (ArgumentNullException) { }
            }
        }

        private static void SetRenderQueueSafe(Material material)
        {
            if (material != null) material.renderQueue = 3000;
        }

        #endregion

        #region Utility

        private static bool Eq(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        #endregion

        #region Answer DTOs

        [Serializable] private class DistanceAnswer { public float distance_m; public float confidence; }
        [Serializable] private class SizeAnswer { public string larger; public float confidence; }
        [Serializable] private class DepthAnswer { public string closer; public float confidence; }
        [Serializable] private class RoughnessAnswer { public float roughness; public float confidence; }
        [Serializable] private class ColorAnswer { public string color_name; public int[] rgb; public float confidence; public int offset_r; public int offset_g; public int offset_b; }
        [Serializable] private class NumerosityAnswer { public string more_side; public float confidence; }
        [Serializable] private class WeightAnswer { public string heavier; public float confidence; public string[] judgment_basis; public int cue_ratio_appearance; public int cue_ratio_size; public int cue_ratio_lighting; }
        [Serializable] private class LetterAnswer { public string letter; public float confidence; }
        [Serializable] private class ChangeDetectionAnswer { public bool changed; public string category; public float confidence; }

        #endregion
    }
}
