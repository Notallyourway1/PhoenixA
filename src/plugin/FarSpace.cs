using UnityEngine;

namespace PhoenixSky
{
    // Phoenix A is three billion billion metres from Kerbol, and neither the game nor the mods that draw its skies were made
    // for that. This brings together what puts them right: see each part for what goes wrong without it, and HeatGuard for
    // the one that keeps crafts from burning.
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class FarSpace : MonoBehaviour
    {
        public static FarSpace Here { get; private set; }

        void Start()
        {
            Here = this;
            DontDestroyOnLoad(this);
            Arrivals.Hook();
            GateMarks.Hook();
            GateContracts.Hook();
            MapOrigin.Hook();
            LocalSun.Hook();
            SkyMods.Hook();
            StockSuns.Hook();
            GroundStations.Hook();
            HomeLight.Hook();
            AngleGuard.Hook();
            MapFloor.Hook();
            MapOpens.Hook();
            WorldGlow.Hook();
            Debug.Log("[PhoenixSky] far space: ready");
        }

        void Update()
        {
            HomeLight.Keep();
            MapFloor.Keep();
            // the star of the world you are at, before its light is needed
            if (FlightGlobals.fetch != null) LocalSun.EachFrame(LocalSun.Here());
            if (HomeLight.Warning != null && HighLogic.LoadedScene == GameScenes.SPACECENTER && Time.timeSinceLevelLoad > 2) HomeLight.Say();
        }

        // while no camera draws
        void LateUpdate()
        {
            if (FlightGlobals.fetch != null) SkyMods.EachFrame(LocalSun.Here());
            GateMarks.EachFrame();
            WorldGlow.EachFrame();
        }

        // the game's events want a listener that is an object
        public void Arrived(GameEvents.HostedFromToAction<Vessel, CelestialBody> move) { Arrivals.Arrived(move.host, move.to); }
        public void TookOver(Vessel craft) { GateMarks.TookOver(craft); }
        public void Shifted(Vector3d by, Vector3d besides) { SkyMods.Shifted(by); }
        public void MapOpened() { MapOpens.Opened(); }
        public void MapClosed() { MapOpens.Closed(); }
        public void SceneLeaving(GameScenes to) { MapOpens.Forget(); }
    }
}
