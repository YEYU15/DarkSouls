using UnityEngine;

public class EnemyInput : UserInputInterface
{
    void Start()
    {
        // RB = true;
    }

    void Update()
    {
        CalculateDirectionMagVec();
    }
}
