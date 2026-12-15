using UnityEngine;

namespace ViceEmporium.ViceUI
{
    // An element that @media hides in some profiles (display:none). It is active only while
    // both the game and the current profile show it, so neither side overrides the other.
    // Game code toggles it through ViceBindings.Show or SetShown; ViceResponsive sets the profile.
    [DisallowMultipleComponent]
    public sealed class ViceProfileGate : MonoBehaviour
    {
        [SerializeField] bool shownByGame=true;
        [SerializeField] bool shownByProfile=true;
        public bool ShownByGame=>shownByGame;
        public bool ShownByProfile=>shownByProfile;

        public void Configure(bool game,bool profile)
        {
            shownByGame=game;
            shownByProfile=profile;
            Sync();
        }
        public void SetShown(bool visible) { shownByGame=visible; Sync(); }
        public void SetProfile(bool visible) { shownByProfile=visible; Sync(); }
        void Sync()
        {
            bool active=shownByGame && shownByProfile;
            if(gameObject.activeSelf!=active) gameObject.SetActive(active);
        }
    }
}
