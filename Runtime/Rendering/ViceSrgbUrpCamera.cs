using System;
using System.Reflection;
using UnityEngine;

namespace ViceEmporium.ViceUI
{
    // This package is still installable in Built-in and other pipelines. Only the
    // temporary camera created by the URP-only renderer uses this optional type.
    internal static class ViceSrgbUrpCamera
    {
        const string DataTypeName =
            "UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime";
        static Type dataType;
        static PropertyInfo renderPostProcessing, renderShadows;

        internal static void Configure(Camera isolatedCamera)
        {
            if (dataType == null)
            {
                dataType = Type.GetType(DataTypeName, false);
                renderPostProcessing = dataType?.GetProperty("renderPostProcessing", BindingFlags.Instance | BindingFlags.Public);
                renderShadows = dataType?.GetProperty("renderShadows", BindingFlags.Instance | BindingFlags.Public);
            }
            if (renderPostProcessing?.PropertyType != typeof(bool) || !renderPostProcessing.CanWrite ||
                renderShadows?.PropertyType != typeof(bool) || !renderShadows.CanWrite)
                throw new NotSupportedException("Could not safely configure the installed URP capture camera.");
            var data = isolatedCamera.GetComponent(dataType) ?? isolatedCamera.gameObject.AddComponent(dataType);
            renderPostProcessing.SetValue(data, false);
            renderShadows.SetValue(data, false);
            if ((bool)renderPostProcessing.GetValue(data) || (bool)renderShadows.GetValue(data))
                throw new InvalidOperationException("The isolated URP capture camera did not retain its configuration.");
        }
    }
}
