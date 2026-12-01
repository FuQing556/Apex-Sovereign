using UnityEngine;

namespace Apex {
// Two small shared textures encode the light arriving at the street and the exact
// positions of the fixtures visible in a wet reflection. They are independent of FPS.
[ExecuteAlways]
public sealed class MarinaFloodlights : MonoBehaviour {
    public Vector3[] fixtures;
    // xyz in track coordinates; w selects the same spectrum as the street light field.
    public Vector4[] signs;
    public Texture2D irradiance;
    public Texture2D positions;
    public Texture2D festivalCampaigns;
    public Material roadSurface;
    public Vector4 fieldUV;
    readonly Light[] nearby = new Light[4];
    int previous = -1;
    float next;

    public void BindLighting() {
        Shader.SetGlobalFloat("_MarinaLampCount", positions && fixtures != null ? fixtures.Length : 0);
        Shader.SetGlobalVector("_MarinaFieldUV", fieldUV);
        Shader.SetGlobalTexture("_MarinaIrradiance", irradiance ? irradiance : Texture2D.blackTexture);
        Shader.SetGlobalTexture("_MarinaLightPositions", positions ? positions : Texture2D.blackTexture);
        var media=roadSurface?roadSurface.GetTexture("_MediaSources"):null;
        var images=roadSurface?roadSurface.GetTexture("_Artwork"):null;
        var circuit=GetComponent<Circuit>();
        int stations=circuit && circuit.mapCenterline!=null?circuit.mapCenterline.Length:0;
        bool active=irradiance && positions && media && images && stations>0;
        Shader.SetGlobalVector("_MarinaLacquerGrid",active?
            new Vector4(irradiance.width,irradiance.height,1f/stations,media.width):Vector4.zero);
        Shader.SetGlobalTexture("_MarinaLacquerPanels",media?media:Texture2D.blackTexture);
        Shader.SetGlobalTexture("_MarinaLacquerArtwork",images?images:Texture2D.blackTexture);
        Shader.SetGlobalTexture("_MarinaFestivalCampaigns",festivalCampaigns?festivalCampaigns:Texture2D.blackTexture);
    }

    void OnEnable() {
        BindLighting();
        if(Application.isPlaying && !TryGetComponent<MarinaWeather>(out _))
            gameObject.AddComponent<MarinaWeather>();
    }

    void Start() {
        if (!Application.isPlaying || fixtures == null || fixtures.Length < nearby.Length) return;
        for (int i = 0; i < nearby.Length; i++) {
            var lamp = new GameObject("Moving-vehicle illumination");
            lamp.transform.SetParent(transform, false);
            var light = lamp.AddComponent<Light>();
            light.type = LightType.Point;
            light.shadows = LightShadows.None;
            nearby[i] = light;
        }
    }

    static Color LightColour(int code) {
        switch (code) {
        case 2: return new Color(1,.83f,.63f);
        case 3:case 11: return new Color(.17f,.9f,1);
        case 4:case 12: return new Color(1,.24f,.53f);
        case 5: return new Color(1,.6f,.28f);
        case 6: return new Color(.12f,1,.71f);
        case 7: return new Color(.67f,.3f,1);
        case 8: return new Color(.21f,.58f,1);
        default: return new Color(.83f,.92f,1);
        }
    }

    void LateUpdate() {
        if (!Application.isPlaying || !nearby[0] || Time.unscaledTime < next) return;
        next = Time.unscaledTime + .10f;
        var camera = Camera.main;
        if (!camera) return;
        var p = camera.transform.position;
        int index = 0;
        float best = float.MaxValue;
        for (int i=0; i<fixtures.Length; i++) {
            float sq = (p-fixtures[i]).sqrMagnitude;
            if (sq < best) { best = sq; index = i; }
        }
        if (index != previous) {
            previous = index;
            for (int j=0; j<3; j++) {
                int id=(index+j-1+fixtures.Length)%fixtures.Length;
                nearby[j].transform.position = fixtures[id];
                nearby[j].color = LightColour(id%9<3?2:1);
                nearby[j].range=32;
                nearby[j].intensity=36;
            }
        }
        best=42*42;
        int nearest=-1;
        if (signs != null) for (int i=0; i<signs.Length; i++) {
            float sq = (p-(Vector3)signs[i]).sqrMagnitude;
            if(sq<best) {best=sq;nearest=i;}
        }
        var accent=nearby[3];
        accent.enabled=nearest>=0;
        if(nearest>=0) {
            accent.transform.position=(Vector3)signs[nearest];
            accent.color=LightColour(Mathf.RoundToInt(signs[nearest].w));
            accent.range=32;
            accent.intensity=signs[nearest].w>=11?8:24;
        }
    }

    void OnDisable() {
        Shader.SetGlobalTexture("_MarinaFestivalCampaigns",Texture2D.blackTexture);
        Shader.SetGlobalVector("_MarinaLacquerGrid",Vector4.zero);
        Shader.SetGlobalTexture("_MarinaLacquerPanels",Texture2D.blackTexture);
        Shader.SetGlobalTexture("_MarinaLacquerArtwork",Texture2D.blackTexture);
        Shader.SetGlobalFloat("_MarinaLampCount",0);
        Shader.SetGlobalTexture("_MarinaIrradiance",Texture2D.blackTexture);
    }
}
}
