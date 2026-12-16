using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using ViceEmporium.ViceUI;
using ViceEmporium.ViceUI.Editor;
static class ViceBasicCheck
{
    public static void Run(){
        try{
            var prefab=ViceUIPrefabBuilder.Build("Basic","Input","Assets/Generated");
            var rows=prefab.GetComponentInChildren<ViceList>();
            if(!rows || rows.Capacity!=2 || !prefab.GetComponentInChildren<Button>()) throw new Exception("Expected a button and two rows");
            if(Directory.Exists("Assets/ViceEmporium")) throw new Exception("Project resources present");
            File.WriteAllText("basic-result.txt","OK "+Application.unityVersion+" two rows and refresh, no game assets");
            EditorApplication.Exit(0);
        }catch(Exception e){File.WriteAllText("basic-result.txt",e.ToString());EditorApplication.Exit(1);}
    }
}
