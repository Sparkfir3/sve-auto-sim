using System;
using UnityEngine;
using Sirenix.OdinInspector;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Sparkfire.Utility;

namespace SVESimulator
{
    public class DiceController : MonoBehaviour
    {
        [Title("Runtime Data"), SerializeField]
        private List<Animator> diceObjectPool;

        [field: Title("Settings"), SerializeField]
        public float RollDuration { get; private set; } = 2f;
        [SerializeField]
        private SerializedDictionary<int, string> animatorKeys;
        [SerializeField]
        private float diceSpacing = 2f;

        [Title("Object References"), SerializeField]
        private List<Transform> localDiceSpawnPoints;
        [SerializeField]
        private List<Transform> opponentDiceSpawnPoints;
        [SerializeField, AssetsOnly]
        private GameObject dicePrefab;

        // ------------------------------

        [Title("Debug"), Button]
        public void RollDice(bool isLocalPlayerRoll = true, int result = 1) => RollDice(isLocalPlayerRoll, new int[] { result, result });
        public void RollDice(bool isLocalPlayerRoll, int[] rollResults, Action onComplete = null)
        {
            StartCoroutine(RollCoroutine(isLocalPlayerRoll, rollResults, onComplete));
        }

        private IEnumerator RollCoroutine(bool isLocalPlayerRoll, int[] rollResults, Action onComplete = null)
        {
            for(int i = 0; i < rollResults.Length; i++)
            {
                Animator die = GetDice();
                die.transform.parent = isLocalPlayerRoll ? localDiceSpawnPoints[i] : opponentDiceSpawnPoints[i];
                die.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                die.Play(animatorKeys.GetValueOrDefault(rollResults[i], "Roll"));
            }
            yield return new WaitForSeconds(RollDuration);
            for(int i = 0; i < diceObjectPool.Count; i++)
                diceObjectPool[i].gameObject.SetActive(false);
            onComplete?.Invoke();
        }

        private Animator GetDice()
        {
            Animator die = diceObjectPool.FirstOrDefault(x => !x.gameObject.activeInHierarchy);
            if(!die)
            {
                die = Instantiate(dicePrefab, transform).GetComponent<Animator>();
                diceObjectPool.Add(die);
            }
            die.gameObject.SetActive(true);
            return die;
        }
    }
}
