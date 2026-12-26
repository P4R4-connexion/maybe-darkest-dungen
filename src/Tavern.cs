using System.Drawing.Drawing2D;

namespace Bellfall;

internal enum InnPanel { None, Roster, Resume, Party, Supplies, Outside }

internal sealed partial class Storybook
{
    // Fixed crop of the 1440 × 640 illustration. Only the keeper moves.
    const float InnScale=810f/640;
    const int InnCrop=16;
    int candidate, swap=-1;
    InnPanel partyReturn;
    long lastInnTick;
    int innTime;
    internal InnPanel InnPage { get; private set; }

    void EnterInn()
    {
        OpenInnPanel(InnPanel.None);
        innTime=0;
        lastInnTick=Now;
    }

    void OpenInnPanel(InnPanel panel)
    {
        if (panel==InnPanel.Party && InnPage!=InnPanel.Party)
            partyReturn=InnPage is InnPanel.Roster or InnPanel.Resume ? InnPage : InnPanel.None;
        swap=-1;
        InnPage=panel;
    }

    void BackFromPanel() => OpenInnPanel(InnPage switch
    {
        InnPanel.Resume => InnPanel.Roster,
        InnPanel.Party => partyReturn,
        _ => InnPanel.None
    });

    const int DoorSwitch=512, DoorEnd=672;
    int doorTime=-1;
    void OpenDoor()
    {
        doorTime=0;
        lastInnTick=Now;
        swap=-1;
    }

    void ShowRoster() => OpenInnPanel(InnPanel.Roster);

    void ReadResume(int index)
    {
        candidate=index;
        OpenInnPanel(InnPanel.Resume);
    }

    void HireGuest()
    {
        if (InnPage==InnPanel.Resume && Run.Hire(Run.Companions[candidate]))
            ShowRoster();
    }

    void SelectMember(int index)
    {
        if (InnPage!=InnPanel.Party) OpenInnPanel(InnPanel.Party);
        if (swap<0) swap=index;
        else
        {
            if (swap!=index) Run.Swap(swap,index);
            swap=-1;
        }
    }

    void InnKey(Keys key)
    {
        if (doorTime>=0) return;
        if (InnPage==InnPanel.Outside)
        {
            if (key==Keys.Enter) Depart();
            if (key==Keys.Escape)
            {
                if (swap>=0) swap=-1;
                else OpenDoor();
            }
            return;
        }
        if (key==Keys.Escape) { BackFromPanel(); return; }
        if (InnPage is InnPanel.Roster or InnPanel.Resume)
        {
            if (key is >= Keys.D1 and <= Keys.D3) ReadResume(key-Keys.D1);
            if (key is >= Keys.NumPad1 and <= Keys.NumPad3) ReadResume(key-Keys.NumPad1);
            if (key==Keys.Enter) HireGuest();
            return;
        }
        if (InnPage==InnPanel.Supplies && key==Keys.Enter) Run.Buy();
        if (InnPage!=InnPanel.None) return;
        switch (key)
        {
            case Keys.E: ShowRoster(); break;
            case Keys.P: OpenInnPanel(InnPanel.Party); break;
            case Keys.B: OpenInnPanel(InnPanel.Supplies); break;
            case Keys.Enter: OpenDoor(); break;
        }
    }

    bool InnTick(bool fixedStep)
    {
        if (InnPage==InnPanel.Outside && doorTime<0) return false;
        long now=Now;
        int ms=fixedStep ? 32 : (int)Math.Clamp(now-lastInnTick,0,100);
        lastInnTick=now;
        if (doorTime>=0)
        {
            int before=doorTime;
            doorTime+=ms;
            if (before<DoorSwitch && doorTime>=DoorSwitch)
                OpenInnPanel(InnPage==InnPanel.Outside?InnPanel.None:InnPanel.Outside);
            if (doorTime>=DoorEnd) doorTime=-1;
        }
        if (InnPage!=InnPanel.Outside) innTime=(innTime+ms)%KeeperLoop;
        return true;
    }

    const int KeeperLoop=10800;
    RectangleF Innkeeper()
    {
        // The counter lip and the edge of the kitchen curtain occlude the sprite.
        // Coordinates are for sketch-taproom scaled to 1440 × 640.
        int t=innTime;
        if (t is >=8600 and <10100) return RectangleF.Empty;
        float x=519, y=208;
        int frame;
        if (t<3200 || t>=10100)
        {
            frame=t is >=1600 and <3200 ? 1 : 0;
            x+=16*MathF.Sin(MathF.Tau*t/800);
            if (t>=10100) y+=180*MathF.Pow((KeeperLoop-t)/700f,2);
        }
        else if (t<3900) frame=2;
        else if (t<5800)
        {
            frame=3;
            y+=2*MathF.Sin((t-3900)*MathF.PI/950);
        }
        else
        {
            int travel=Math.Max(0,t-6200);
            frame=4+(travel/190)%2;
            x+=travel*.17f;
            y-=4*Math.Abs(MathF.Sin(travel*MathF.PI/190));
            // Step down into the narrow, visible stretch of floor by the curtain.
            float turn=Math.Clamp((x-817)/104,0,1);
            y+=27*turn*turn*(3-2*turn);
        }
        var state=g.Save();
        using var path=new GraphicsPath();
        path.AddPolygon(new PointF[] {
            new(417,150),new(913,150),new(922,240),new(949,292),
            new(978,334),new(973,355),new(961,463),new(923,463),
            new(923,411),new(934,392),new(946,392),new(946,387),new(417,387) });
        g.SetClip(path);
        var atlas=art["keeper"];
        int cell=atlas.Width/3;
        g.DrawImage(atlas,new RectangleF(x-115,y,230,230),
            new RectangleF(frame%3*cell,frame/3*cell,cell,cell),GraphicsUnit.Pixel);
        if (frame==3)
        {
            // A glint runs down the pour and a few bubbles rise above the rim.
            float flow=t%300/300f;
            Oval(x-5+10*flow,y+120+13*flow,3,4,C(0xffefad));
            for (int i=0;i<3;i++)
            {
                float rise=(t+207*i)%620/620f;
                float size=4*(1-rise);
                Oval(x+10+i*4,y+137-18*rise,size,size,Cream);
            }
        }
        g.Restore(state);
        // Only the counter area opens the roster.
        var hit=new RectangleF((x-81)*InnScale-InnCrop,y*InnScale,162*InnScale,Math.Max(0,387-y)*InnScale);
        return RectangleF.Intersect(hit,new(0,0,841,490));
    }
}
