using Firebase.Database;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

[System.Serializable]
public abstract class BaseRD
{
    [JsonIgnore][SerializeField] protected List<string> m_PathsList = new();
    [JsonIgnore][SerializeField] protected string m_classType;

    // m_root는 외부에서 직접 수정하지 않도록 관리
    [JsonIgnore] protected DatabaseReference m_root;

    public List<string> Paths => m_PathsList;
    public string classType => m_classType;

    // document 프로퍼티 호출 시 경로가 없으면 자동 생성 (Lazy Loading)
    [JsonIgnore]
    public DatabaseReference document
    {
        get
        {
            if (m_root == null) SetDocument();
            return m_root;
        }
    }

    // 자식 클래스에서 데이터를 정의할 초기화 메서드
    public virtual void init() { }

    // Firebase 경로 설정
    public virtual void SetDocument()
    {
        // RDManager가 아직 초기화되지 않았다면 null 방지
        if (RDManager.Instance.database == null) return;

        m_root = RDManager.Instance.database.RootReference;
        foreach (var path in m_PathsList)
        {
            m_root = m_root.Child(path);
        }
    }
    //public Dictionary<string, object> ToDictionary()
    //{
    //    var dict = new Dictionary<string, object>();
    //    var fields = this.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance);

    //    foreach (var field in fields)
    //    {
    //        if (field.GetCustomAttribute<NonSerializedAttribute>() != null) continue;

    //        object value = field.GetValue(this);

    //        if (value == null)
    //        {
    //            dict[field.Name] = null;
    //            continue;
    //        }

    //        // --- 여기서 리스트 처리 로직 추가 ---
    //        if (value is System.Collections.IList list)
    //        {
    //            // 리스트는 그대로 담아도 되지만, 
    //            // Firebase가 제대로 인식하게 하려면 명시적으로 배열로 변환하는 것이 안전합니다.
    //            var listAsObject = new System.Collections.Generic.List<object>();
    //            foreach (var item in list)
    //            {
    //                listAsObject.Add(item);
    //            }
    //            dict[field.Name] = listAsObject;
    //        }
    //        else if (value is BaseRD nestedObj)
    //        {
    //            dict[field.Name] = nestedObj.ToDictionary();
    //        }
    //        else
    //        {
    //            // 리스트가 아닌 일반 데이터(int, string 등)
    //            dict[field.Name] = value;
    //        }
    //    }
    //    return dict;
    //}
}