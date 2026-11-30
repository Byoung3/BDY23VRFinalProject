using UnityEngine;
using UnityEngine.InputSystem;

public class HandLightOreFeeder : MonoBehaviour
{
    [Header("VR Input")]
    public InputActionProperty aButtonAction;

    [Header("Held Ore Setup")]
    public GameObject lightOreHandPrefab;
    public Transform handHoldPoint;

    private GameObject activeHeldOre;

    public bool IsHoldingOre => activeHeldOre != null;

    void Update()
    {
        if (LightOreGameManager.Instance != null && LightOreGameManager.Instance.IsGameEnded)
        {
            ClearHeldOre();
            return;
        }

        if (aButtonAction.action != null && aButtonAction.action.WasPressedThisFrame())
        {
            if (IsHoldingOre)
            {
                ClearHeldOre();
            }
            else
            {
                SpawnOreInHand();
            }
        }
    }

    private void SpawnOreInHand()
    {
        if (lightOreHandPrefab == null || LightOreGameManager.Instance == null) return;
        if (!LightOreGameManager.Instance.HasLightOre(1)) return;

        Transform parent = handHoldPoint != null ? handHoldPoint : transform;
        activeHeldOre = Instantiate(lightOreHandPrefab, parent);
        activeHeldOre.transform.localPosition = Vector3.zero;
        activeHeldOre.transform.localRotation = Quaternion.identity;

        HeldLightOre heldComponent = activeHeldOre.GetComponent<HeldLightOre>();
        if (heldComponent == null)
        {
            heldComponent = activeHeldOre.AddComponent<HeldLightOre>();
        }
        heldComponent.Initialize(this);
    }

    public void NotifyOreConsumed()
    {
        activeHeldOre = null;
    }

    public void ClearHeldOre()
    {
        if (activeHeldOre != null)
        {
            Destroy(activeHeldOre);
            activeHeldOre = null;
        }
    }
}