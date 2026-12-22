using Arcatech.Texts;
using Arcatech.Usables;
using KBCore.Refs;
using UnityEngine;

namespace Arcatech.UI
{
    public class UsablePanel : ValidatedMonoBehaviour
    {
        [SerializeField, Child] private TerminalActionSlot slot;
        [SerializeField] private TMPro.TextMeshProUGUI titleText;
        [SerializeField] private TMPro.TextMeshProUGUI descriptionText;

        public void SetInformation(IUsable data, UnitActionType action = UnitActionType.None)
        {
            slot.Bind(action, data, null, null, inspection: true);
            titleText.text = data.Description.Title;
            descriptionText.text = data.Description.Text;   
        }
        public void SetInformation(SerializedUsableStrategy data, UnitActionType action)
        {
            slot.BindInspection(action, data);
            titleText.text = data.description.Title;
            descriptionText.text = data.description.Text;
        }
    }
}
