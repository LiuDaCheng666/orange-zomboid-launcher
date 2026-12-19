package zombie.gameStates;
/** Synthetic boundary for initial world callbacks. No game implementation included. */
public final class IngameState {
    private final Runnable start;
    public IngameState(Runnable start) { this.start = start; }
    public void enter() { start.run(); }
}
