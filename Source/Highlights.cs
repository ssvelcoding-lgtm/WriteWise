using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

sealed class Highlights:Adorner {
    readonly TextBox box;
    public Edit[] Items=new Edit[0];
    public Highlights(TextBox element):base(element){
        box=element;IsHitTestVisible=false;ClipToBounds=true;
        box.AddHandler(ScrollViewer.ScrollChangedEvent,new ScrollChangedEventHandler((s,e)=>InvalidateVisual()));
        box.SizeChanged+=(s,e)=>InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc){
        if(!box.IsLoaded||box.ActualWidth<1||box.LineCount<1)return;
        int first=box.GetFirstVisibleLineIndex(),last=box.GetLastVisibleLineIndex();
        if(first<0||last<0)return;
        foreach(var item in Items){
            if(item.Start<0||item.End>box.Text.Length)continue;
            int top=Math.Max(first,box.GetLineIndexFromCharacterIndex(item.Start));
            int bottom=Math.Min(last,box.GetLineIndexFromCharacterIndex(item.End-1));
            var pen=new Pen(item.Kind=="Clarity"?Brushes.SteelBlue:Brushes.IndianRed,1.7);
            for(int i=top;i<=bottom;i++){
                int a=box.GetCharacterIndexFromLineIndex(i);
                int b=Math.Min(a+box.GetLineLength(i),item.End);
                if(a<0||b<=a)continue;
                var l=box.GetRectFromCharacterIndex(Math.Max(a,item.Start));
                var r=box.GetRectFromCharacterIndex(b-1,true);
                if(!l.IsEmpty&&!r.IsEmpty&&Math.Abs(l.Y-r.Y)<1)
                    dc.DrawLine(pen,new Point(l.Left,l.Bottom-1),new Point(r.Right,l.Bottom-1));
            }
        }
    }
}
