namespace Laboratory.Core
{
    /// <summary>
    /// Contract for entities capable of receiving and processing input payloads.
    /// Decouples hardware input drivers from gameplay entity logic.
    /// </summary>
    public interface IControllable
    {
        /// <summary>
        /// Processes an input payload command.
        /// </summary>
        /// <param name="payload">The input state payload.</param>
        void ProcessInput(in EntityInputPayload payload);
    }
}
