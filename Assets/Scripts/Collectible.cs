using System;
using UnityEngine;

public class Collectible : MonoBehaviour
{
    public static event Action OnCollected;

    // TOTAL disponível para outros scripts (somente leitura pública)
    public static int Total { get; private set; }

    void Awake()
    {
        // Conta este coletável no total quando nasce na cena
        Total++;
    }

    void OnDestroy()
    {
        // Remove do total quando for destruído
        Total = Mathf.Max(0, Total - 1);
    }

    void Update()
    {
        // Efeito de rotação
        transform.localRotation = Quaternion.Euler(90f, Time.time * 100f, 0);
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            OnCollected?.Invoke();
            Destroy(gameObject);
        }
    }
}
