using UnityEngine;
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
            if (modesPanel != null) modesPanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (openWorldPanel != null) openWorldPanel.SetActive(false);
            SelectCity(selectedCityId);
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
            if (modesPanel != null) modesPanel.SetActive(!modesPanel.activeSelf);
        }

        public void ToggleSettings()
        {
            if (settingsPanel != null) settingsPanel.SetActive(!settingsPanel.activeSelf);
        }

        public void ToggleOpenWorld()
        {
            if (openWorldPanel != null) openWorldPanel.SetActive(!openWorldPanel.activeSelf);
        }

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
