namespace Bellfall;

internal sealed partial class Storybook
{
    // The room is one location in the dungeon. Its screen coordinates never
    // enter the corridor distance / turn counter, even at a wall or doorway.
    const int RoomStart=735, FloorLine=424, RoomGap=176;
    readonly List<(Keys Key,int X,int Y)> roomControls=[];
    long roomSample;
    float stride;
    internal PointF RoomLead { get; private set; }=new(RoomStart,FloorLine);
    bool MovingInRoom=>roomControls.Count!=0;

    void HoldRoom(Keys key,int dx,int dy=0)
    {
        RoomTick();
        if(roomControls.Any(c=>c.Key==key)) return;
        roomControls.Add((key,dx,dy));
        roomSample=Now;
    }

    bool RoomTick()
    {
        if(!MovingInRoom || Run.Scene!=Scene.Map) return false;
        long now=Now;
        float seconds=Math.Clamp(now-roomSample,0,4000)/1000f;
        roomSample=now;
        int dx=roomControls.LastOrDefault(c=>c.X!=0).X;
        int dy=roomControls.LastOrDefault(c=>c.Y!=0).Y;
        float x=Math.Clamp(RoomLead.X+seconds*dx*330,RoomGap*(Run.Team.Count-1)+94,1346);
        float y=Math.Clamp(RoomLead.Y+seconds*dy*105,396,452);
        stride+=(Math.Abs(x-RoomLead.X)+Math.Abs(y-RoomLead.Y))/155;
        RoomLead=new(x,y);
        if(dx!=0 && (x==RoomGap*(Run.Team.Count-1)+94 || x==1346))
            roomControls.RemoveAll(c=>c.X==dx);
        if(dy!=0 && y is 396 or 452) roomControls.RemoveAll(c=>c.Y==dy);
        return true;
    }

    // Retain the frame the player saw. Simulation has already made one
    // atomic scene change, so even a skipped midpoint cannot repeat a drop.
    const int FadeMs=200;
    internal const int TransitionMs=2*FadeMs+48;
    Bitmap? previousFrame;
    long fadeStart;
    internal bool Transitioning=>previousFrame!=null;

    void ChangeScene()
    {
        StopTravel();
        CancelPointer();
        RoomLead=new(RoomStart,FloorLine);
        stride=0;
        turnTime=null;
        previousFrame?.Dispose();
        previousFrame=(Bitmap)page.Clone();
        fadeStart=Now;
    }

    void FinishFade()
    {
        previousFrame?.Dispose();
        previousFrame=null;
    }

    void DrawFade(long t)
    {
        if(previousFrame==null) return;
        if(t<FadeMs) g.DrawImageUnscaled(previousFrame,0,0);
        float amount=Math.Clamp(Math.Min(t,TransitionMs-t)/(float)FadeMs,0,1);
        amount=amount*amount*(3-2*amount);
        Box(new(0,0,1440,810),C(0x0e0b15,(int)(amount*255)));
        hits.Clear();
    }
}
