// Opaque native sibling above WebView2, already painted while the runtime starts.
sealed class StartupScreen : Control {
    readonly Image frame;
    readonly Stream source;
    readonly System.Windows.Forms.Timer pulse=new(){Interval=32};
    readonly long epoch=Environment.TickCount64;
    Rectangle track;
    public void StartMotion(){pulse.Start();}
    public StartupScreen(){
        source=typeof(StartupScreen).Assembly.GetManifestResourceStream("STORM.startup.png")!;
        frame=Image.FromStream(source);
        BackColor=Color.FromArgb(9,8,17);
        Dock=DockStyle.Fill;
        TabStop=false;
        pulse.Tick+=(_,_)=>{if(!track.IsEmpty)Invalidate(track);};
        SetStyle(ControlStyles.Opaque|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|
            ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        g.Clear(BackColor);
        float scale=Math.Min(ClientSize.Width/(float)frame.Width,ClientSize.Height/(float)frame.Height);
        int w=(int)Math.Round(frame.Width*scale),h=(int)Math.Round(frame.Height*scale);
        if(w<=0||h<=0)return;
        int left=(ClientSize.Width-w)/2,top=(ClientSize.Height-h)/2;
        g.DrawImage(frame,new Rectangle(left,top,w,h));
        if(!pulse.Enabled)return;
        // Match .bootRail in the 1920 x 1080 startup asset.
        track=Rectangle.Round(new RectangleF(left+755*scale,top+598*scale,410*scale,Math.Max(1,4*scale)));
        float span=track.Width*.45f;
        if(span<1)return;
        float phase=(Environment.TickCount64-epoch)%1150/1150f;
        float x=track.Left-span+(track.Width+span)*phase;
        using var shine=new System.Drawing.Drawing2D.LinearGradientBrush(
            new PointF(x,0),new PointF(x+span,0),Color.Transparent,Color.Transparent);
        shine.InterpolationColors=new System.Drawing.Drawing2D.ColorBlend {
            Positions=[0,.5f,1],Colors=[Color.Transparent,Color.FromArgb(219,170,255),Color.Transparent]
        };
        g.IntersectClip(track);
        g.FillRectangle(shine,x,track.Top,span,track.Height);
    }
    protected override void Dispose(bool disposing){
        if(disposing){pulse.Dispose();frame.Dispose();source.Dispose();}
        base.Dispose(disposing);
    }
}