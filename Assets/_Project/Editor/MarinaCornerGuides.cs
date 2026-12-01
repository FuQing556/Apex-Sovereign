using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Apex.Editor {
public static class MarinaCornerGuides {
    const string Folder = "Assets/_Project/Tracks/MarinaBay";
    const string ScenePath = "Assets/_Project/Scenes/MarinaBay.unity";
    const string Group = "Marina corner approach guides";
    const int Frame = 0x26303a, Steel = 0x697480, Rubber = 0x121820;
    const int White = 0xfff5da, Amber = 0xffca80, Cyan = 0x68e7ff, Rose = 0xff559a;
    static readonly Vector3 Up = Vector3.up;

    // The 100 and 50 m signs on the original city course are measured to its timing lines.
    // Fit the new faces to those same posts; retain that datum for the extra 150 m boards.
    readonly struct Road {
        readonly MarinaStreets streets;
        readonly Vector3[] points;
        readonly int gate;
        public readonly int turn;

        public Road(Circuit course, MarinaStreets streets, int gateIndex) {
            this.streets = streets;
            points = course.mapCenterline;
            gate = MarinaStreets.Nearest(points, course.gates[gateIndex].position);
            var before = MarinaStreets.Forward(points, Index(gate, -38, points.Length));
            var after = MarinaStreets.Forward(points, Index(gate, 38, points.Length));
            turn = Vector3.SignedAngle(before, after, Up) > 0 ? 1 : -1;
        }

        static int Index(int origin, float metres, int count) =>
            (origin + Mathf.RoundToInt(metres * count / MarinaStreets.LapMetres) + count) % count;
        int At(float metres) => Index(gate, metres, points.Length);
        public Vector3 Centre(float metres) => points[At(metres)];
        public Vector3 Forward(float metres) => MarinaStreets.Forward(points, At(metres));
        public Vector3 Outside(float metres) => -turn * Vector3.Cross(Up, Forward(metres));
        public Vector3 Verge(float metres, float setback) {
            var p = Centre(metres);
            return p + Outside(metres) * (streets.Width(p) * .5f + setback);
        }
    }

    static void DistanceBoard(MarinaGeometry mesh, Road road, int metres) {
        var station = -metres;
        var forward = road.Forward(station);
        var right = Vector3.Cross(Up, forward);
        var foot = road.Verge(station, 1.50f);
        // A forward-folded cassette covers the original small face in full.
        // Numbers are above the 2.85 m catch screen, even from the inside lane.
        var face = foot - forward * .18f + Up * 3.28f;
        mesh.Box(face, 2.94f, 3.06f, .16f, Frame, forward);
        mesh.Box(face - forward * .09f + Up * .47f, 2.73f, 1.88f, .05f, Rubber, forward);
        mesh.Lettering(metres.ToString(), face - forward * .127f + Up * .52f, forward, .151f, White);
        for (int i = 0; i < metres / 50; i++) {
            var stripe = face - forward * .13f - Up * .67f + right * (i - (metres / 50 - 1) * .5f) * .48f;
            mesh.Box(stripe, .27f, .40f, .035f, Amber, forward);
        }
        if (metres == 150) mesh.Beam(foot - Up * .10f, foot + Up * 2.06f, .085f, Steel);
        mesh.Beam(foot + Up * 1.87f, face + Up * .86f + forward * .23f, .075f, Steel);
    }

    static void CornerChevron(MarinaGeometry mesh, Road road, float station) {
        var foot = road.Verge(station, 1.75f);
        var forward = (foot - road.Centre(station - 35f)).normalized;
        var right = Vector3.Cross(Up, forward);
        var board = foot + Up * 3.81f;
        mesh.Beam(foot - Up * .10f, board, .073f, Steel);
        mesh.Box(board, 2.16f, 1.53f, .14f, Rubber, forward);
        // Continuous faces have no alpha, emissive outline or extra dynamic lights.
        var a = board - forward * .082f;
        for (int i = -1; i <= 1; i += 2) {
            var p = a + right * (i * .44f);
            Vector3 Pt(float x, float y) => p + right * (x * road.turn) + Up * y;
            void Bar(Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3) {
                if (road.turn > 0) mesh.Quad(v0,v1,v2,v3,Amber);
                else mesh.Quad(v3,v2,v1,v0,Amber);
            }
            Bar(Pt(-.43f,.59f), Pt(-.06f,.59f), Pt(.45f,0), Pt(.08f,0));
            Bar(Pt(.08f,0), Pt(.45f,0), Pt(-.06f,-.59f), Pt(-.43f,-.59f));
        }
    }

    static void ExitReflectors(MarinaGeometry mesh, Road road, float from, float to) {
        for (float s = from; s <= to; s += 11f) {
            var outward = road.Outside(s);
            var forward = road.Forward(s);
            var top = road.Verge(s, .15f) + Up * .96f;
            // Bolt the same shoe to the concrete cap or to the top steel quay rail.
            mesh.Box(top + Up * .080f, .32f, .21f, .64f, Frame, forward);
            var tab = top + Up * .138f - outward * .085f;
            mesh.Box(tab, .17f, .13f, .49f, White, forward);
        }
    }

    static void Beacon(MarinaGeometry mesh, Road road, int gate) {
        // The quay head has just 4.3 m of dry land beyond the asphalt. Its signal
        // is a narrow twin sail bolted to the quay, not an inland-width billboard.
        bool quay = gate == 13;
        float station = quay ? -22f : -9f;
        var foot = road.Verge(station, quay ? 2.85f : 7.1f);
        var forward = (foot - road.Centre(-145f)).normalized;
        var right = Vector3.Cross(Up, forward);
        Vector3 At(float x,float y,float z = 0) => foot + right * x + Up * y + forward * z;
        void Box(float x,float y,float z,float w,float h,float d,int colour) =>
            mesh.Box(At(x,y,z),w,h,d,colour,forward);
        void Tube(float xa,float ya,float xb,float yb,float radius,int colour) =>
            mesh.Beam(At(xa,ya,-.23f),At(xb,yb,-.23f),radius,colour,6);
        if (quay) {
            Box(0,.13f,0,1.34f,.43f,1.34f,Steel);
            Box(0,7f,0,.42f,13.75f,.56f,Frame);
            // Back-to-back marine pennants. The long diagonal and two tips read at distance.
            mesh.Triangle(At(0,14),At(0,8),At(2.55f,8),0x344b61,true);
            mesh.Triangle(At(-.30f,11.9f),At(-2.16f,6.45f),At(-.30f,6.45f),0x456273,true);
            Tube(0,14,2.55f,8,.135f,Cyan);
            Tube(-.30f,11.9f,-2.16f,6.45f,.125f,White);
            Tube(-2.16f,6.45f,-.30f,6.45f,.098f,White);
            Tube(0,8,2.55f,8,.10f,Cyan);
            return;
        }

        // Two solid footings and a cross-braced cabinet below the festival marquee.
        foreach (int side in new[] {-1,1}) {
            Box(side*2.5f,.12f,0,1.03f,.40f,1.30f,Steel);
            Box(side*2.5f,3.85f,0,.31f,7.54f,.52f,Frame);
        }
        mesh.Beam(At(-2.5f,3.85f),At(2.5f,6.4f),.105f,Steel);
        mesh.Beam(At(2.5f,3.85f),At(-2.5f,6.4f),.105f,Steel);
        Box(0,7.55f,0,7.44f,1.98f,.76f,Frame);
        bool sunset = gate == 3;
        mesh.Lettering(sunset ? "AFTERGLOW" : "ARCADE",At(0,7.55f,-.408f),forward,sunset ? .122f : .148f,White);
        if (sunset) {
            // A stepped sunset disc is a single recognizable silhouette in rain.
            const float radius = 3.1f;
            for (int row = 0; row < 7; row++) {
                float y = -.85f + row * .55f;
                float width = 2 * Mathf.Sqrt(radius * radius - y * y);
                Box(0,9.57f + y,0,width,.37f + row*.021f,.36f,row < 3 ? Rose : Amber);
            }
            Box(0,9.8f,.22f,.32f,5.4f,.28f,Steel);
        } else {
            for (int i = 0; i < 2; i++) {
                float halfWidth = 3.30f - i * .89f, crown = 13.1f - i * .88f;
                int colour = i == 0 ? Cyan : White;
                Tube(-halfWidth,8.48f,-halfWidth,crown-1.35f,.16f,colour);
                Tube(-halfWidth,crown-1.35f,-halfWidth+1.35f,crown,.16f,colour);
                Tube(-halfWidth+1.35f,crown,halfWidth-1.35f,crown,.16f,colour);
                Tube(halfWidth-1.35f,crown,halfWidth,crown-1.35f,.16f,colour);
                Tube(halfWidth,crown-1.35f,halfWidth,8.48f,.16f,colour);
            }
        }
    }

    internal static void Install(Circuit course) {
        var streets = new MarinaStreets();
        if (course.mapCenterline.Length != MarinaStreets.Count || course.gates.Length != streets.gateIndices.Length)
            throw new InvalidOperationException("The guide survey requires the Marina Bay route.");
        var material = AssetDatabase.LoadAssetAtPath<Material>(Folder+"/City night.mat");
        if (!material) throw new InvalidOperationException("Missing Marina architecture material.");
        var old = course.transform.Find(Group);
        if (old) UnityEngine.Object.DestroyImmediate(old.gameObject);
        var root = new GameObject(Group).transform;
        root.SetParent(course.transform,false);
        foreach (int gate in new[] {3,5,13}) {
            var road = new Road(course,streets,gate);
            var mesh = new MarinaGeometry();
            Beacon(mesh,road,gate);
            foreach (int distance in new[] {150,100,50}) DistanceBoard(mesh,road,distance);
            foreach (float s in new[] {-32f,0f,32f}) CornerChevron(mesh,road,s);
            if (gate == 13) {
                // These are two successive lefts. Carry the cue through the short
                // linking straight and mark the true exit after the second arc.
                var second = new Road(course,streets,14);
                DistanceBoard(mesh,second,50);
                CornerChevron(mesh,second,-21f);
                CornerChevron(mesh,second,17f);
                ExitReflectors(mesh,second,31f,93f);
            } else ExitReflectors(mesh,road,48f,117f);
            if (gate == 5) {
                // The next two city corners reverse direction. The stored GR86 lap
                // still has substantial sideslip here. Alternate the visible bank
                // of arrows and leave a clear gap between the two instructions.
                var right = new Road(course,streets,6);
                var left = new Road(course,streets,7);
                DistanceBoard(mesh,right,100);
                DistanceBoard(mesh,right,50);
                CornerChevron(mesh,right,-33f);
                CornerChevron(mesh,right,11f);
                DistanceBoard(mesh,left,100);
                DistanceBoard(mesh,left,50);
                CornerChevron(mesh,left,-32f);
                CornerChevron(mesh,left,8f);
                CornerChevron(mesh,left,40f);
                ExitReflectors(mesh,left,54f,108f);
            }
            mesh.Save(Folder,gate==3 ? "Afterglow right approach" : gate==5 ? "Arcade left approach" :
                "Quay double left approach",root,material);
        }
    }

    [MenuItem("Apex/Maps/Refresh Marina corner guides")]
    public static void Refresh() {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Bake Marina corner guides in Edit Mode.");
        var previous = SceneManager.GetActiveScene();
        var opened = SceneManager.GetSceneByPath(ScenePath);
        if (opened.isLoaded && opened.isDirty) throw new InvalidOperationException("Save the open Marina scene first.");
        bool close = !opened.isLoaded;
        var scene = close ? EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive) : opened;
        try {
            SceneManager.SetActiveScene(scene);
            var course = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Circuit>()).Single();
            Install(course);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the Marina guides.");
            AssetDatabase.SaveAssets();
        } finally {
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            if (close) EditorSceneManager.CloseScene(scene,true);
        }
    }
}
}
