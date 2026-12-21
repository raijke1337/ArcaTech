using UnityEngine;
namespace Arcatech.Texts
{
    public enum DialogueStyle { Auto, Speech, Console, Thought }

    [CreateAssetMenu(fileName = "New Dialogue Character", menuName = "Game/Dialogues/Dialogue Char")]
    public class DialogueCharacter : ScriptableObject
    {
        public string CharacterName;
        public DialogueStyle DefaultStyle = DialogueStyle.Speech;
    }
}
