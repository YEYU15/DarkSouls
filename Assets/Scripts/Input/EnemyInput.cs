using UnityEngine;

public class EnemyInput : UserInput
{
    void Start()
    {
        RB = true;
    }

    void Update()
    {
        CalculateDirectionMagVec();
    }
}
