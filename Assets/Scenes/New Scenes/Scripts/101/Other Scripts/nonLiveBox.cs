using UnityEngine;
using UnityEngine.EventSystems;
using System.Collections;

namespace U2L1
{
    public class nonLivingBox : MonoBehaviour, IDropHandler
    {
        [Header("Correct Feedback")]
        [SerializeField] private GameObject check;
        [SerializeField] private AudioSource correctAudio;

        [Header("Wrong Feedback")]
        [SerializeField] private GameObject x;

        [SerializeField] private float showDuration = 2f;

        // 🔹 ADD
        private Animator animator;

        private void Awake()
        {
            if (check != null) check.SetActive(false);
            if (x != null) x.SetActive(false);

            // 🔹 ADD
            animator = GetComponent<Animator>();
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (eventData.pointerDrag == null) return;

            // 🔹 ADD
            animator?.SetBool("isColliding", true);

            GameObject item = eventData.pointerDrag;
            UIDragItem dragItem = item.GetComponent<UIDragItem>();

            if (item.CompareTag("Living"))
            {
                ShowCheck();
                dragItem?.MarkDroppedOnValidBox();
                dragItem?.HideItem();
            }
            else
            {
                ShowX();
            }
        }

        private void ShowCheck()
        {
            if (correctAudio != null)
                correctAudio.Play();

            StartCoroutine(ShowForSeconds(check));
        }

        private void ShowX()
        {
            StartCoroutine(ShowForSeconds(x));
        }

        private IEnumerator ShowForSeconds(GameObject obj)
        {
            if (obj == null) yield break;

            obj.SetActive(true);
            yield return new WaitForSeconds(showDuration);
            obj.SetActive(false);

            // 🔹 ADD: reset animation
            animator?.SetBool("isColliding", false);
        }
    }

}