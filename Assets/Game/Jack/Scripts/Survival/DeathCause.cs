namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Why Jack died. Thirst and hunger are built in; anything else (a captor, a fall, a trap) uses
    /// <see cref="Killed"/> with its own line, so later chapters can add killers without touching the death screen.
    /// </summary>
    public readonly struct DeathCause
    {
        /// <summary>Short stable id, handy for saves or analytics.</summary>
        public readonly string Id;

        /// <summary>The line shown on the death screen, e.g. "Jack died of thirst."</summary>
        public readonly string Message;

        public DeathCause(string id, string message) { Id = id; Message = message; }

        public static DeathCause Thirst => new DeathCause("thirst", "Jack died of thirst.");
        public static DeathCause Hunger => new DeathCause("hunger", "Jack died of hunger.");

        /// <summary>Jack was killed by someone or something. Pass a short line, or leave it for the default.</summary>
        public static DeathCause Killed(string message = "Jack was killed.") => new DeathCause("killed", message);
    }
}
