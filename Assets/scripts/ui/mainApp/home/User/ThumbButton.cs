using BoardItems;
using UnityEngine;
using UnityEngine.UI;

public class ThumbButton : MonoBehaviour
{

    [SerializeField] Image thumb;
    [SerializeField] GameObject loading;
    [SerializeField] GameObject selected;
    [SerializeField] GameObject done;
    System.Action<string> OnClick;
    string id;
    ThumbBinding thumbBinding;

    public void Init(string id, System.Action<string> OnClick)
    {
        this.id = id;
        this.OnClick = OnClick;
        LoadImage(id);
        SetDone(false);
    }
    public void OnClicked()
    {
        OnClick(id);
    }
    protected void LoadImage(string id) {
        FilmData fd = Data.Instance.scenesData.filmsData.Find(x => x.id == id);
        if (fd != null) {
            thumbBinding ??= new ThumbBinding(thumb, loading);
            thumbBinding.SetSource(BoardItems.BoardData.MetadataTypes.stories.ToString(), fd.id, fd.timestamp, fd.userID);
            thumbBinding.SetVisibility(ThumbVisibility.Visible);
        } else {
            Debug.LogError("Couldn´t find Film Metadata with ID " + id);
        }
    }
    void OnDestroy()
    {
        thumbBinding?.Release();
    }
    public void SetSelected(bool isOn)
    {
        selected.SetActive(isOn);
    }
    public void SetDone(bool isOn)
    {
        done.SetActive(isOn);
    }
}
