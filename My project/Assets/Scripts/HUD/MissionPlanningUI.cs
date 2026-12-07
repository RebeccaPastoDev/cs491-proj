using UnityEngine;
using UnityEngine.UI;
using TMPro;
public class MissionPlanningUI : MonoBehaviour
{
    public MissionController controller;
    public TMP_Dropdown destinationDropdown;
    public Toggle findWaterToggle, collectWaterToggle, depositWaterToggle, returnToBaseToggle;
    public TMP_Text assignedTasksText, routeOverviewText, progressText;
    public Slider progressSlider;
    public Button assignMissionButton;
    public SwitchHUDPage pageSwitcher;
    Toggle[] toggles;
    void Start()
    {
        toggles = new[] { findWaterToggle, collectWaterToggle, depositWaterToggle, returnToBaseToggle };
        for (int i = 0; i < 4; i++) { int index = i; if (toggles[i] != null) toggles[i].onValueChanged.AddListener(v => { if (controller != null) controller.SelectTask(index, v); }); }
        if (assignMissionButton != null) assignMissionButton.onClick.AddListener(AssignMission);
    

        if (controller != null)
        {
         bool local = controller.useLocalSimulation;

         SetToggleLabel(findWaterToggle,
              local ? "Navigate to Water Station" : "Find Water");

         SetToggleLabel(collectWaterToggle,
              local ? "Navigate to Charging Station" : "Collect Water");

         SetToggleLabel(depositWaterToggle,
             local ? "Navigate to Home Base" : "Deposit Water at Tank");

          SetToggleLabel(returnToBaseToggle,
              local ? "Return to Starting Position" : "Return to Base");
        }

    
    }
    void LateUpdate()
    {
        if (controller == null || toggles == null) return;
        for (int i = 0; i < 4; i++) if (toggles[i] != null) toggles[i].SetIsOnWithoutNotify(controller.Selection[i]);
        if (assignedTasksText != null) assignedTasksText.text = controller.TaskList;
        if (routeOverviewText != null) { routeOverviewText.richText = true; routeOverviewText.text = controller.Route; }
        if (progressText != null) progressText.text = controller.Status;
        if (assignMissionButton != null) assignMissionButton.interactable = controller.CanAssign;
        if (progressSlider != null) { progressSlider.minValue = 0; progressSlider.maxValue = 1; progressSlider.wholeNumbers = false; progressSlider.interactable = false; progressSlider.SetValueWithoutNotify(controller.Fraction); }
    }
    public void AssignMission() { if (controller == null || !controller.CanAssign) return; controller.AssignMission(); if (pageSwitcher != null) pageSwitcher.ShowProgress(); }
    public void FindWaterDone() => controller?.FindWaterDone();
    public void CollectWaterDone() => controller?.CollectWaterDone();
    public void DepositWaterDone() => controller?.DepositWaterDone();
    public void ReturnToBaseDone() => controller?.ReturnToBaseDone();
    public void MarkTaskDone(string task) => controller?.MarkTaskDone(task);



private void SetToggleLabel(Toggle toggle, string text)
{
    if (toggle == null) return;

    TMP_Text label = toggle.GetComponentInChildren<TMP_Text>(true);

    if (label != null)
        label.text = text;
}

}
