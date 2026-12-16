using UnityEngine;

namespace MiniGames.Demolition
{
    // A physical figure of the demolition game (a block, a target or the thrown one): the root of its Rigidbody2D.
    // It keeps the hardest hit it got, for the game to read
    public class DemolitionBody : MonoBehaviour
    {
        public Rigidbody2D Body { get; private set; }
        // Relative speed of the hardest hit since the game read it last
        public float HardestHit { get; set; }

        public void Init(Rigidbody2D body)
        {
            Body = body;
        }

        void OnCollisionEnter2D(Collision2D collision)
        {
            float speed = collision.relativeVelocity.magnitude;
            if (speed > HardestHit) HardestHit = speed;
        }
    }
}
