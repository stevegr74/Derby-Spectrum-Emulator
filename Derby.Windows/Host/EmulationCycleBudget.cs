namespace Derby
{
    internal struct EmulationCycleBudget
    {
        private double balance;

        public int Accrue(double elapsedTStates, int catchUpLimit)
        {
            balance = Math.Min(balance + elapsedTStates, catchUpLimit);
            return (int)Math.Max(0, balance);
        }

        public void Consume(int executedTStates)
        {
            // A whole instruction can overrun the budget. Charge the excess to the next tick.
            balance -= executedTStates;
        }

        public void Reset() => balance = 0;
    }
}
