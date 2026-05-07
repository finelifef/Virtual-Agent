#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace VRPerception.UI.EditorTools
{
    /// <summary>
    /// 独立的编辑器预览窗口：一键切换场景中所有 <see cref="WSHumanInputDialog"/>
    /// 实例的任务面板，方便在 Unity Scene/Game View 中修改、润色每个实验的布局，
    /// 无需 Play 或打包到 Pico。
    /// </summary>
    public class WSHumanInputDialogPreviewWindow : EditorWindow
    {
        private const string TaskIdKey = "VRP.WSDialog.PreviewTaskId";

        [MenuItem("VRPerception/UI/任务面板预览窗口 %#&p")]
        public static void ShowWindow()
        {
            var w = GetWindow<WSHumanInputDialogPreviewWindow>("任务面板预览");
            w.minSize = new Vector2(320f, 380f);
            w.Show();
        }

        private Vector2 _scroll;
        private int _selectedIndex;
        private bool _autoApplyOnSelect = true;
        private bool _alsoIncludeInactive = true;

        private void OnEnable()
        {
            var saved = EditorPrefs.GetString(TaskIdKey, WSHumanInputDialogEditor.Tasks[0].TaskId);
            _selectedIndex = 0;
            for (int i = 0; i < WSHumanInputDialogEditor.Tasks.Length; i++)
            {
                if (string.Equals(WSHumanInputDialogEditor.Tasks[i].TaskId, saved, System.StringComparison.OrdinalIgnoreCase))
                {
                    _selectedIndex = i;
                    break;
                }
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("WSHumanInputDialog 任务面板预览", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "一键切换当前场景里所有 WSHumanInputDialog 实例的显示，专注于某一个实验任务的面板，\n" +
                "便于在 Unity 内修改布局、字体、文案，避免每次都打包到 Pico 上验证。",
                MessageType.Info);

            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            // 任务选择
            var tasks = WSHumanInputDialogEditor.Tasks;
            var names = new string[tasks.Length];
            for (int i = 0; i < tasks.Length; i++) names[i] = tasks[i].DisplayName;

            EditorGUI.BeginChangeCheck();
            _selectedIndex = EditorGUILayout.Popup("预览任务", _selectedIndex, names);
            if (EditorGUI.EndChangeCheck())
            {
                EditorPrefs.SetString(TaskIdKey, tasks[_selectedIndex].TaskId);
                if (_autoApplyOnSelect) ApplyToAllDialogs(tasks[_selectedIndex].TaskId);
            }

            _autoApplyOnSelect = EditorGUILayout.Toggle(
                new GUIContent("切换任务时自动 Apply", "勾选后，改变上方下拉即刻应用到所有 dialog。"),
                _autoApplyOnSelect);

            _alsoIncludeInactive = EditorGUILayout.Toggle(
                new GUIContent("包含非激活 GameObject",
                    "开启：查找场景中所有 WSHumanInputDialog 组件，包括当前处于关闭状态的。关闭：只作用于当前激活的。"),
                _alsoIncludeInactive);

            EditorGUILayout.Space();

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Apply 到所有 Dialog", GUILayout.Height(26)))
                {
                    ApplyToAllDialogs(tasks[_selectedIndex].TaskId);
                }
                if (GUILayout.Button("Hide All Panels", GUILayout.Height(26)))
                {
                    ForEachDialog(d => WSHumanInputDialogEditor.SetAllGroupsActive(d, false));
                }
                if (GUILayout.Button("Show All Panels", GUILayout.Height(26)))
                {
                    ForEachDialog(d => WSHumanInputDialogEditor.SetAllGroupsActive(d, true));
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Game View 可见性", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("面向 Main Camera", GUILayout.Height(22)))
                {
                    ForEachDialog(d => WSHumanInputDialogEditor.PlaceInFrontOfCamera(d, useSceneCamera: false));
                }
                if (GUILayout.Button("面向 Scene Camera", GUILayout.Height(22)))
                {
                    ForEachDialog(d => WSHumanInputDialogEditor.PlaceInFrontOfCamera(d, useSceneCamera: true));
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("场景中找到的 Dialog", EditorStyles.boldLabel);

            var dialogs = FindDialogs();
            if (dialogs.Count == 0)
            {
                EditorGUILayout.HelpBox("当前场景未发现 WSHumanInputDialog。", MessageType.Warning);
            }
            else
            {
                foreach (var d in dialogs)
                {
                    if (d == null) continue;
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.ObjectField(d, typeof(WSHumanInputDialog), true);
                        if (GUILayout.Button("定位", GUILayout.Width(48)))
                        {
                            WSHumanInputDialogEditor.FocusInSceneView(d);
                        }
                        if (GUILayout.Button("仅对此 Apply", GUILayout.Width(100)))
                        {
                            WSHumanInputDialogEditor.ApplyTaskPreview(d, tasks[_selectedIndex].TaskId);
                            Selection.activeGameObject = d.gameObject;
                        }
                    }
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private void ApplyToAllDialogs(string taskId)
        {
            ForEachDialog(d => WSHumanInputDialogEditor.ApplyTaskPreview(d, taskId));
        }

        private void ForEachDialog(System.Action<WSHumanInputDialog> action)
        {
            foreach (var d in FindDialogs())
            {
                if (d != null) action(d);
            }
        }

        private List<WSHumanInputDialog> FindDialogs()
        {
            var list = new List<WSHumanInputDialog>();
            var all = _alsoIncludeInactive
                ? Resources.FindObjectsOfTypeAll<WSHumanInputDialog>()
                : (WSHumanInputDialog[])FindObjectsOfType(typeof(WSHumanInputDialog));
            foreach (var d in all)
            {
                if (d == null) continue;
                // 跳过 prefab asset / 预制体模式下的非场景对象
                if (!d.gameObject.scene.IsValid()) continue;
                if (EditorUtility.IsPersistent(d.gameObject)) continue;
                list.Add(d);
            }
            return list;
        }
    }
}
#endif
