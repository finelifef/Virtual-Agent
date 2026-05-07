#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace VRPerception.UI.EditorTools
{
    /// <summary>
    /// WSHumanInputDialog 的自定义 Inspector：
    /// 允许在 Unity Editor（Edit Mode / Play Mode）下直接预览每个实验任务的面板布局，
    /// 无需 Play、无需打包到 Pico。修改完成后再运行时所有面板会按原逻辑由
    /// <see cref="WSHumanInputDialog.PrepareDialogForTask"/> 切换显示。
    /// </summary>
    [CustomEditor(typeof(WSHumanInputDialog))]
    public class WSHumanInputDialogEditor : Editor
    {
        private const string TaskIdKey = "VRP.WSDialog.PreviewTaskId";

        // 与 WSHumanInputDialog.PrepareDialogForTask 保持一致的 taskId 列表
        internal static readonly TaskPreviewEntry[] Tasks =
        {
            new TaskPreviewEntry("distance_compression",       "Distance / 距离压缩"),
            new TaskPreviewEntry("depth_jnd_staircase",        "Depth JND / 深度 JND"),
            new TaskPreviewEntry("horizon_cue_integration",    "Horizon Cue / 地平线线索"),
            new TaskPreviewEntry("semantic_size_bias",         "Size Bias / 语义大小"),
            new TaskPreviewEntry("material_roughness",         "Material Roughness / 材质粗糙度"),
            new TaskPreviewEntry("color_constancy_adjustment", "Color Constancy / 颜色恒常"),
            new TaskPreviewEntry("numerosity_comparison",      "Numerosity / 数量比较"),
            new TaskPreviewEntry("visual_weight_judgment",     "Visual Weight / 视觉重量"),
            new TaskPreviewEntry("visual_crowding",            "Visual Crowding / 视觉拥挤"),
            new TaskPreviewEntry("change_detection",           "Change Detection / 变化检测"),
        };

        // 面板 SerializedProperty 名称（与 WSHumanInputDialog 私有字段保持一致）
        private static readonly string[] AllGroupFieldNames =
        {
            "distanceGroup",
            "sizeBiasGroup",
            "roughnessGroup",
            "colorGroup",
            "weightGroup",
            "crowdingGroup",
            "changeDetectionGroup",
        };

        private int _selectedIndex;
        private bool _showPreview = true;

        private void OnEnable()
        {
            var saved = EditorPrefs.GetString(TaskIdKey, Tasks[0].TaskId);
            _selectedIndex = IndexOfTaskId(saved);
            if (_selectedIndex < 0) _selectedIndex = 0;
        }

        public override void OnInspectorGUI()
        {
            var dialog = (WSHumanInputDialog)target;

            _showPreview = EditorGUILayout.BeginFoldoutHeaderGroup(_showPreview, "任务面板 Editor 预览");
            if (_showPreview)
            {
                DrawPreviewSection(dialog);
            }
            EditorGUILayout.EndFoldoutHeaderGroup();

            EditorGUILayout.Space();
            DrawDefaultInspector();
        }

        private void DrawPreviewSection(WSHumanInputDialog dialog)
        {
            EditorGUILayout.HelpBox(
                "选择一个任务后点击 Apply：只有该任务对应的 Group 会在 Scene/Game 视图中显示，便于在 Unity 里修改和润色布局，无需打包到 Pico。\n" +
                "运行时仍由 PrepareDialogForTask 按 taskId 切换，该预览只影响 Editor 显示。",
                MessageType.Info);

            using (new EditorGUI.IndentLevelScope())
            {
                var names = new string[Tasks.Length];
                for (int i = 0; i < Tasks.Length; i++) names[i] = Tasks[i].DisplayName;

                EditorGUI.BeginChangeCheck();
                _selectedIndex = EditorGUILayout.Popup("预览任务", _selectedIndex, names);
                if (EditorGUI.EndChangeCheck())
                {
                    EditorPrefs.SetString(TaskIdKey, Tasks[_selectedIndex].TaskId);
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Apply Preview", GUILayout.Height(26)))
                    {
                        ApplyTaskPreview(dialog, Tasks[_selectedIndex].TaskId);
                    }
                    if (GUILayout.Button("Show All", GUILayout.Height(26)))
                    {
                        SetAllGroupsActive(dialog, true);
                    }
                    if (GUILayout.Button("Hide All", GUILayout.Height(26)))
                    {
                        SetAllGroupsActive(dialog, false);
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("面向 Main Camera（Game View 可见）", GUILayout.Height(22)))
                    {
                        PlaceInFrontOfCamera(dialog, useSceneCamera: false);
                    }
                    if (GUILayout.Button("面向 Scene Camera", GUILayout.Height(22)))
                    {
                        PlaceInFrontOfCamera(dialog, useSceneCamera: true);
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("定位到 Scene View", GUILayout.Height(22)))
                    {
                        FocusInSceneView(dialog);
                    }
                    if (GUILayout.Button("打开独立预览窗口", GUILayout.Height(22)))
                    {
                        WSHumanInputDialogPreviewWindow.ShowWindow();
                    }
                }
            }
        }

        #region Public static API（供 EditorWindow 复用）

        internal static void ApplyTaskPreview(WSHumanInputDialog dialog, string taskId)
        {
            if (dialog == null) return;

            bool isDistance = Eq(taskId, "distance_compression");
            bool isDepthJnd = Eq(taskId, "depth_jnd_staircase");
            bool isHorizon = Eq(taskId, "horizon_cue_integration");
            bool isSizeBias = Eq(taskId, "semantic_size_bias");
            bool isRoughness = !string.IsNullOrEmpty(taskId) &&
                               taskId.StartsWith("material_roughness", System.StringComparison.OrdinalIgnoreCase);
            bool isColor = Eq(taskId, "color_constancy_adjustment");
            bool isNumerosity = Eq(taskId, "numerosity_comparison");
            bool isWeight = Eq(taskId, "visual_weight_judgment");
            bool isCrowding = Eq(taskId, "visual_crowding");
            bool isChange = Eq(taskId, "change_detection");

            bool usesDistanceGroup = isDistance || isHorizon;
            bool usesSizeBiasGroup = isSizeBias || isNumerosity || isDepthJnd;

            var so = new SerializedObject(dialog);

            // 对话框根节点要显示
            SetActiveByProp(so, "dialogRoot", true);

            SetActiveByProp(so, "distanceGroup", usesDistanceGroup);
            SetActiveByProp(so, "sizeBiasGroup", usesSizeBiasGroup);
            SetActiveByProp(so, "roughnessGroup", isRoughness);
            SetActiveByProp(so, "colorGroup", isColor);
            SetActiveByProp(so, "weightGroup", isWeight);
            SetActiveByProp(so, "crowdingGroup", isCrowding);
            SetActiveByProp(so, "changeDetectionGroup", isChange);

            // Numerosity 下要显示 optionEqualToggle，其它 A/B 任务隐藏
            SetOptionalToggleActive(so, "optionEqualToggle", isNumerosity);

            // Change Detection 的类型子面板默认隐藏（只有勾选 "Changed" 才显示）
            SetActiveByProp(so, "changeTypeSubGroup", false);

            ApplyLabels(so, taskId, isDistance, isDepthJnd, isHorizon, isSizeBias, isRoughness,
                isColor, isNumerosity, isWeight, isCrowding, isChange);

            EditorUtility.SetDirty(dialog);
            MarkSceneDirty(dialog);
            SceneView.RepaintAll();
        }

        internal static void SetAllGroupsActive(WSHumanInputDialog dialog, bool active)
        {
            if (dialog == null) return;
            var so = new SerializedObject(dialog);
            SetActiveByProp(so, "dialogRoot", true);
            foreach (var name in AllGroupFieldNames)
            {
                SetActiveByProp(so, name, active);
            }
            EditorUtility.SetDirty(dialog);
            MarkSceneDirty(dialog);
            SceneView.RepaintAll();
        }

        internal static void PlaceInFrontOfCamera(WSHumanInputDialog dialog, bool useSceneCamera)
        {
            if (dialog == null) return;

            Camera cam = useSceneCamera
                ? (SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.camera : null)
                : Camera.main;

            var canvas = dialog.GetComponent<Canvas>();
            if (canvas != null)
            {
                if (canvas.renderMode != RenderMode.WorldSpace)
                {
                    Undo.RecordObject(canvas, "Set Canvas WorldSpace");
                    canvas.renderMode = RenderMode.WorldSpace;
                }
                if (!useSceneCamera && canvas.worldCamera == null && cam != null)
                {
                    Undo.RecordObject(canvas, "Set Canvas worldCamera");
                    canvas.worldCamera = cam;
                }
            }

            if (cam == null)
            {
                Debug.LogWarning("[WSHumanInputDialogEditor] 未找到目标 Camera。Game View 预览需要场景中存在 Main Camera。");
                return;
            }

            Undo.RecordObject(dialog.transform, "Place Dialog in Front of Camera");
            var camT = cam.transform;
            dialog.transform.position = camT.position + camT.forward * 1.3f + camT.up * -0.05f;
            dialog.transform.rotation = Quaternion.LookRotation(dialog.transform.position - camT.position, camT.up);

            EditorUtility.SetDirty(dialog.transform);
            MarkSceneDirty(dialog);
            SceneView.RepaintAll();
        }

        internal static void FocusInSceneView(WSHumanInputDialog dialog)
        {
            if (dialog == null) return;
            Selection.activeGameObject = dialog.gameObject;
            SceneView.FrameLastActiveSceneView();
        }

        #endregion

        #region Helpers

        private static bool Eq(string a, string b) =>
            string.Equals(a, b, System.StringComparison.OrdinalIgnoreCase);

        private static int IndexOfTaskId(string taskId)
        {
            for (int i = 0; i < Tasks.Length; i++)
            {
                if (Eq(Tasks[i].TaskId, taskId)) return i;
            }
            return -1;
        }

        private static void SetActiveByProp(SerializedObject so, string propertyName, bool active)
        {
            var prop = so.FindProperty(propertyName);
            if (prop == null || prop.propertyType != SerializedPropertyType.ObjectReference) return;
            var go = prop.objectReferenceValue as GameObject;
            if (go == null) return;
            if (go.activeSelf == active) return;
            Undo.RecordObject(go, "Preview Task Panel Active");
            go.SetActive(active);
            EditorUtility.SetDirty(go);
        }

        private static void SetOptionalToggleActive(SerializedObject so, string propertyName, bool active)
        {
            var prop = so.FindProperty(propertyName);
            if (prop == null || prop.propertyType != SerializedPropertyType.ObjectReference) return;
            var toggle = prop.objectReferenceValue as Toggle;
            if (toggle == null) return;
            var go = toggle.gameObject;
            if (go.activeSelf == active) return;
            Undo.RecordObject(go, "Preview Toggle Active");
            go.SetActive(active);
            EditorUtility.SetDirty(go);
        }

        private static void ApplyLabels(SerializedObject so, string taskId,
            bool isDistance, bool isDepthJnd, bool isHorizon, bool isSizeBias, bool isRoughness,
            bool isColor, bool isNumerosity, bool isWeight, bool isCrowding, bool isChange)
        {
            // 更新顶部任务标签，使 Editor 中就能看到面板当前 "属于哪个任务"
            SetTextByProp(so, "taskLabel", $"Task: {GetDisplayName(taskId)}");
            SetTextByProp(so, "trialLabel", "Trial: 1");

            string prompt;
            if (isDistance) prompt = "Estimate distance to the object (m). Set confidence.\n请估计前方物体距离（米），并设置置信度。";
            else if (isDepthJnd) prompt = "Which sphere is closer, A (Left) or B (Right)?\n哪个球更近？A（左） / B（右）。";
            else if (isHorizon) prompt = "Estimate distance to the red sphere (m).\n请估计红球的距离（米）。";
            else if (isSizeBias) prompt = "Which object looks larger, A or B?\n哪个物体看起来更大？A / B。";
            else if (isRoughness) prompt = "Estimate roughness (0=mirror, 1=matte). Set confidence.\n估计粗糙度（0=镜面，1=哑光），并设置置信度。";
            else if (isColor) prompt = "Adjust R/G/B until the sphere looks neutral gray.\n调节 R/G/B 至球体呈中性灰色。";
            else if (isNumerosity) prompt = "Which side had more dots? Left / Right / Equal.\n哪一侧点更多？左 / 右 / 相等。";
            else if (isWeight) prompt = "Which cube looks heavier? Check basis and enter cue ratios (sum = 100).\n哪个立方体看起来更重？请勾选依据并输入线索占比（总和=100）。";
            else if (isCrowding) prompt = "Recall the middle target letter (1 uppercase).\n回忆中间的目标字母（1 个大写）。";
            else if (isChange) prompt = "Did the scene change between A and B? Pick type if yes.\n画面 A→B 是否发生变化？若有，选择类型。";
            else prompt = "Complete the input and set confidence.\n请完成输入并设置置信度。";

            SetTextByProp(so, "taskPromptText", prompt);
            SetTextByProp(so, "errorHint", string.Empty);
            SetTextByProp(so, "motionGateHint", string.Empty);
        }

        private static void SetTextByProp(SerializedObject so, string propertyName, string text)
        {
            var prop = so.FindProperty(propertyName);
            if (prop == null || prop.propertyType != SerializedPropertyType.ObjectReference) return;
            var comp = prop.objectReferenceValue as Component;
            if (comp == null) return;

            // 支持 TMP_Text 与 Text 两类
            var tmpType = System.Type.GetType("TMPro.TMP_Text, Unity.TextMeshPro")
                         ?? System.Type.GetType("TMPro.TMP_Text, TextMeshPro-Runtime");
            if (tmpType != null && tmpType.IsInstanceOfType(comp))
            {
                var prop2 = tmpType.GetProperty("text");
                if (prop2 != null)
                {
                    Undo.RecordObject(comp, "Preview Label Text");
                    prop2.SetValue(comp, text);
                    EditorUtility.SetDirty(comp);
                }
                return;
            }

            if (comp is Text legacy)
            {
                Undo.RecordObject(legacy, "Preview Label Text");
                legacy.text = text;
                EditorUtility.SetDirty(legacy);
            }
        }

        private static string GetDisplayName(string taskId)
        {
            foreach (var t in Tasks)
            {
                if (Eq(t.TaskId, taskId)) return t.DisplayName;
            }
            return taskId ?? "Unknown";
        }

        private static void MarkSceneDirty(WSHumanInputDialog dialog)
        {
            if (Application.isPlaying) return;
            if (dialog == null) return;
            var scene = dialog.gameObject.scene;
            if (scene.IsValid() && scene.isLoaded)
            {
                EditorSceneManager.MarkSceneDirty(scene);
            }
        }

        #endregion

        internal readonly struct TaskPreviewEntry
        {
            public readonly string TaskId;
            public readonly string DisplayName;
            public TaskPreviewEntry(string id, string name) { TaskId = id; DisplayName = name; }
        }
    }
}
#endif
