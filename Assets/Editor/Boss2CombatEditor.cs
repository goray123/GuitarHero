using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

[CustomEditor(typeof(Boss2Combat))]
public class Boss2CombatEditor : Editor
{
    private readonly BoxBoundsHandle handle = new BoxBoundsHandle();
    private int selected;
    private bool edit;
    private bool faceLeft;
    private static readonly string[] Names = { "1타", "2타", "3타 꼬리", "점프 할퀴기", "직선 돌진", "기둥킥", "기둥킥 2페이즈", "허리케인", "회전 회오리 공격", "회전 회오리 흡인", "투척 철근" };

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("공격 히트박스 편집", EditorStyles.boldLabel);
        selected=EditorGUILayout.Popup("공격",selected,Names);
        faceLeft=EditorGUILayout.Toggle("왼쪽 방향으로 보기",faceLeft);
        edit=GUILayout.Toggle(edit,"Scene에서 히트박스 드래그", "Button");
        EditorGUILayout.HelpBox("편집 모드에서 중앙을 드래그하면 위치, 테두리를 드래그하면 크기가 바뀝니다. 씬 저장으로 유지되며 프리팹에도 Apply할 수 있습니다. Play 중 변경은 저장되지 않습니다.",MessageType.Info);
        if(GUI.changed)SceneView.RepaintAll();
    }

    private void OnSceneGUI()
    {
        if(!edit)return;
        serializedObject.Update();
        if(selected==7){DrawCircle("hurricaneCenter","hurricaneRadius");return;}
        if(selected==8 || selected==9){DrawCircle("whirlwindCenter",selected==8?"whirlwindRadius":"whirlwindPullRadius");return;}
        var shapes=serializedObject.FindProperty("hitboxes");
        if(shapes==null)return;
        var property=selected==10?serializedObject.FindProperty("rebarHitbox"):selected==5?serializedObject.FindProperty("kickHitbox"):selected==6?serializedObject.FindProperty("phase2KickHitbox"):shapes.GetArrayElementAtIndex(selected);
        Rect rect=property.rectValue;
        var boss=(Boss2Combat)target;
        using(new Handles.DrawingScope(Color.cyan,boss.transform.localToWorldMatrix)){
            Vector3 center=new Vector3(rect.center.x*(faceLeft?-1:1),rect.center.y,0);
            handle.center=center;handle.size=new Vector3(rect.width,rect.height,0);
            handle.axes=PrimitiveBoundsHandle.Axes.X|PrimitiveBoundsHandle.Axes.Y;
            EditorGUI.BeginChangeCheck();
            handle.DrawHandle();
            Vector3 moved=Handles.Slider2D(handle.center,Vector3.forward,Vector3.right,Vector3.up,HandleUtility.GetHandleSize(boss.transform.TransformPoint(center))*.08f,Handles.RectangleHandleCap,Vector2.zero);
            if(EditorGUI.EndChangeCheck()){
                Vector3 result=moved;
                property.rectValue=new Rect(result.x*(faceLeft?-1:1)-handle.size.x*.5f,result.y-handle.size.y*.5f,Mathf.Max(.01f,handle.size.x),Mathf.Max(.01f,handle.size.y));
                serializedObject.ApplyModifiedProperties();
            }
            Handles.Label(center+Vector3.up*(rect.height*.5f+.2f),Names[selected]);
        }
    }
    private void DrawCircle(string centerName,string radiusName)
    {
        var boss=(Boss2Combat)target;
        var offset=serializedObject.FindProperty(centerName);var radius=serializedObject.FindProperty(radiusName);
        using(new Handles.DrawingScope(Color.cyan,boss.transform.localToWorldMatrix)){
            EditorGUI.BeginChangeCheck();Vector3 center=offset.vector2Value;
            center=Handles.Slider2D(center,Vector3.forward,Vector3.right,Vector3.up,HandleUtility.GetHandleSize(boss.transform.TransformPoint(center))*.08f,Handles.RectangleHandleCap,Vector2.zero);
            float r=Handles.RadiusHandle(Quaternion.identity,center,radius.floatValue);
            Handles.DrawWireDisc(center,Vector3.forward,r);
            if(EditorGUI.EndChangeCheck()){offset.vector2Value=center;radius.floatValue=Mathf.Max(.01f,r);serializedObject.ApplyModifiedProperties();}
            Handles.Label(center+Vector3.up*r,Names[selected]);
        }
    }
}
