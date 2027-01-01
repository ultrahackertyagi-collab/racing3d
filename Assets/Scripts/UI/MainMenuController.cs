using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using VelocityRush.Core;
using VelocityRush.Data;

namespace VelocityRush.UI
{
    /// <summary>Wire the MainMenu button OnClick events to these public methods.</summary>
    public class MainMenuController : MonoBehaviour
    {
        [SerializeField] private GameObject modesPanel;
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private GameObject openWorldPanel;
        [SerializeField] private Text cityText;
        [SerializeField] private TrackDefinition defaultTrack;
        [SerializeField] private string selectedCityId = "manhattan";

        private void Start()
        {
            ResolvePanelReferences();
            WireGeneratedButtons();
            if (modesPanel != null) modesPanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (openWorldPanel != null) openWorldPanel.SetActive(false);
            SelectCity(selectedCityId);
        }

        private void ResolvePanelReferences()
        {
            if (modesPanel != null && settingsPanel != null && openWorldPanel != null && cityText != null) return;
            Canvas[] canvases = UnityEngine.Object.FindObjectsOfType<Canvas>(true);
            foreach (Canvas canvas in canvases)
            {
                if (canvas == null) continue;
                if (modesPanel == null) modesPanel = FindPanel(canvas.transform, "ModesPanel");
                if (settingsPanel == null) settingsPanel = FindPanel(canvas.transform, "SettingsPanel");
                if (openWorldPanel == null) openWorldPanel = FindPanel(canvas.transform, "OpenWorldPanel");
                if (cityText == null)
                {
                    Transform city = canvas.transform.Find("OpenWorldPanel/City");
                    if (city != null) cityText = city.GetComponent<Text>();
                }
            }
        }

        private static GameObject FindPanel(Transform canvas, string name)
        {
            Transform panel = canvas.Find(name);
            return panel == null ? null : panel.gameObject;
        }

        private void WireGeneratedButtons()
        {
            Canvas[] canvases = UnityEngine.Object.FindObjectsOfType<Canvas>(true);
            foreach (Canvas canvas in canvases)
            {
                if (canvas == null) continue;
                Transform root = canvas.transform;
                WireButton(root, "Play", Play);
                WireButton(root, "Modes", ToggleModes);
                WireButton(root, "Garage", OpenGarage);
                WireButton(root, "Settings", ToggleSettings);
                WireButton(root, "Quit", Quit);
                WireButton(root, "OpenWorld", ToggleOpenWorld);
                WireButton(root, "ModesPanel/Quick", PlayQuickRace);
                WireButton(root, "ModesPanel/Endless", PlayEndless);
                WireButton(root, "ModesPanel/TimeTrial", PlayTimeTrial);
                WireButton(root, "ModesPanel/Campaign", OpenCampaign);
                WireButton(root, "OpenWorldPanel/Manhattan", SelectManhattan);
                WireButton(root, "OpenWorldPanel/LosAngeles", SelectLosAngeles);
                WireButton(root, "OpenWorldPanel/Miami", SelectMiami);
                WireButton(root, "OpenWorldPanel/FreeDrive", PlayFreeDrive);
                WireButton(root, "OpenWorldPanel/Mission", PlayMission);
                WireButton(root, "OpenWorldPanel/OpenWorldRace", PlayOpenWorldRace);
                WireButton(root, "OpenWorldPanel/Back", ToggleOpenWorld);
            }
        }

        private void WireButton(Transform root, string path, UnityAction action)
        {
            Transform buttonTransform = root.Find(path);
            if (buttonTransform == null) return;
            Button button = buttonTransform.GetComponent<Button>();
            if (button == null) return;
            int persistentCount = button.onClick.GetPersistentEventCount();
            bool hasValidPersistentTarget = false;
            for (int i = 0; i < persistentCount; i++)
                if (button.onClick.GetPersistentTarget(i) != null) { hasValidPersistentTarget = true; break; }
            if (hasValidPersistentTarget) return;

            // Older generated scenes can have no listener or a listener whose controller
            // reference was lost. Only replace the wholly-broken case; valid inspector wiring
            // is never replaced or duplicated.
            for (int i = 0; i < persistentCount; i++)
                button.onClick.SetPersistentListenerState(i, UnityEventCallState.Off);
            button.onClick.AddListener(action);
        }

        public void Play() => PlayQuickRace();
        public void PlayQuickRace() => GameManager.Instance.StartQuickRace(defaultTrack);
        public void PlayEndless() => GameManager.Instance.StartEndless(defaultTrack);
        public void PlayTimeTrial() => GameManager.Instance.StartTimeTrial(defaultTrack);
        public void OpenGarage() => GameManager.Instance.ShowGarage();
        public void OpenCampaign() => GameManager.Instance.ShowLevelSelect();
        public void Quit() => GameManager.Instance.QuitGame();

        public void ToggleModes()
        {
            ResolvePanelReferences();
            if (modesPanel == null) return;
            bool show = !modesPanel.activeSelf || IsPanelOpen(settingsPanel) || IsPanelOpen(openWorldPanel);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (openWorldPanel != null) openWorldPanel.SetActive(false);
            modesPanel.SetActive(show);
        }

        public void ToggleSettings()
        {
            ResolvePanelReferences();
            if (settingsPanel == null) return;
            bool show = !settingsPanel.activeSelf || IsPanelOpen(modesPanel) || IsPanelOpen(openWorldPanel);
            if (modesPanel != null) modesPanel.SetActive(false);
            if (openWorldPanel != null) openWorldPanel.SetActive(false);
            settingsPanel.SetActive(show);
        }

        public void ToggleOpenWorld()
        {
            ResolvePanelReferences();
            if (openWorldPanel == null) return;
            bool show = !openWorldPanel.activeSelf || IsPanelOpen(modesPanel) || IsPanelOpen(settingsPanel);
            if (modesPanel != null) modesPanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            openWorldPanel.SetActive(show);
        }

        private static bool IsPanelOpen(GameObject panel) => panel != null && panel.activeSelf;

        public void SelectCity(string cityId)
        {
            if (cityId != "manhattan" && cityId != "los-angeles" && cityId != "miami") return;
            selectedCityId = cityId;
            if (cityText != null) cityText.text = "CITY: " + cityId.ToUpperInvariant();
        }

        public void SelectManhattan() => SelectCity("manhattan");
        public void SelectLosAngeles() => SelectCity("los-angeles");
        public void SelectMiami() => SelectCity("miami");
        public void PlayFreeDrive() => GameManager.Instance.StartFreeDrive(selectedCityId);
        public void PlayMission() => GameManager.Instance.StartMission(selectedCityId);
        public void PlayOpenWorldRace() => GameManager.Instance.StartOpenWorldRace(selectedCityId);
    }
}
