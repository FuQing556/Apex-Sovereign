using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Apex {
    public enum DrivingAction { Throttle, Brake, Left, Right, Handbrake, Downshift, Upshift, Clutch, Automatic, Reset, Telemetry, Mark }

    public static class DrivingPreferences {
        const string BindingsKey="Apex.Driving.Keys.v1";
        const string DistanceKey="Apex.Chase.Distance",HeightKey="Apex.Chase.Height";
        static readonly Key[] defaults={Key.W,Key.S,Key.A,Key.D,Key.Space,Key.Q,Key.E,Key.LeftCtrl,Key.X,Key.Backspace,Key.F7,Key.F8};
        static readonly string[] titles={"油门","刹车 / 倒车","左转","右转","手刹","降挡","升挡","离合","恢复自动换挡","车辆复位","遥测面板","记录标记"};
        static Key[] keys;
        static string[] labels;
        static float? distance,height;
        public static int Count=>defaults.Length;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reload(){keys=null;labels=null;distance=null;height=null;}
        public static float ChaseDistance {
            get=>distance??(distance=ReadSlider(DistanceKey)).Value;
            set{distance=Mathf.Clamp01(value);PlayerPrefs.SetFloat(DistanceKey,distance.Value);}
        }
        public static float ChaseHeight {
            get=>height??(height=ReadSlider(HeightKey)).Value;
            set{height=Mathf.Clamp01(value);PlayerPrefs.SetFloat(HeightKey,height.Value);}
        }
        static float ReadSlider(string name){
            float value=PlayerPrefs.GetFloat(name,1);
            return float.IsNaN(value) || float.IsInfinity(value)?1:Mathf.Clamp01(value);
        }
        public static string Title(DrivingAction action)=>titles[(int)action];
        public static bool CanAssign(Key key)=>((key>=Key.Space && key<=Key.OEM5) || (key>=Key.F13 && key<=Key.F24)) &&
            key!=Key.Escape && key!=Key.LeftMeta && key!=Key.RightMeta;
        static void Load(){
            if(keys!=null)return;
            var stored=PlayerPrefs.GetString(BindingsKey,"").Split(',');
            var restored=new Key[defaults.Length];
            bool valid=stored.Length==defaults.Length;
            for(int i=0;valid && i<restored.Length;i++){
                valid=int.TryParse(stored[i],out int code) && CanAssign((Key)code) && Array.IndexOf(restored,(Key)code,0,i)<0;
                restored[i]=(Key)code;
            }
            keys=valid?restored:(Key[])defaults.Clone();
            RefreshLabels();
        }
        static void RefreshLabels(){labels=Array.ConvertAll(keys,KeyLabel);}
        public static Key KeyFor(DrivingAction action){Load();return keys[(int)action];}
        public static string Label(DrivingAction action){Load();return labels[(int)action];}
        public static string KeyLabel(Key key){
            switch(key){
                case Key.Space:return "空格";
                case Key.Backspace:return "退格";
                case Key.Enter:return "回车";
                case Key.LeftShift:return "左Shift";case Key.RightShift:return "右Shift";
                case Key.LeftCtrl:return "左Ctrl";case Key.RightCtrl:return "右Ctrl";
                case Key.LeftAlt:return "左Alt";case Key.RightAlt:return "右Alt";
                case Key.UpArrow:return "↑";case Key.DownArrow:return "↓";
                case Key.LeftArrow:return "←";case Key.RightArrow:return "→";
            }
            if(key>=Key.Numpad0 && key<=Key.Numpad9)return "Num"+(key-Key.Numpad0);
            var name=Keyboard.current?[key].displayName;
            return string.IsNullOrEmpty(name)?key.ToString():name;
        }
        public static int Owner(Key key){Load();return Array.IndexOf(keys,key);}
        public static bool TryAssign(DrivingAction action,Key key,bool exchange){
            if(!CanAssign(key))return false;
            int owner=Owner(key),target=(int)action;
            if(owner==target)return true;
            if(owner>=0 && !exchange)return false;
            if(owner>=0)keys[owner]=keys[target];
            keys[target]=key;SaveKeys();return true;
        }
        public static void RestoreKeys(){keys=(Key[])defaults.Clone();SaveKeys();}
        static void SaveKeys(){
            RefreshLabels();
            PlayerPrefs.SetString(BindingsKey,string.Join(",",Array.ConvertAll(keys,k=>(int)k)));
            PlayerPrefs.Save();
        }
        public static bool Held(Keyboard keyboard,DrivingAction action)=>keyboard!=null && keyboard[KeyFor(action)].isPressed;
        public static bool Pressed(Keyboard keyboard,DrivingAction action)=>keyboard!=null && keyboard[KeyFor(action)].wasPressedThisFrame;
        public static bool EditingText(){
            var selected=EventSystem.current?EventSystem.current.currentSelectedGameObject:null;
            if(!selected)return false;
            return (selected.TryGetComponent<TMP_InputField>(out var tmp) && tmp.isFocused) ||
                   (selected.TryGetComponent<InputField>(out var legacy) && legacy.isFocused);
        }
    }
}
