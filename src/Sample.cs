namespace DewWords;

// Original examples for a zero-save preview available on the title screen.
internal sealed class Sample : IMetrics
{
    public const string Lines="Could you drop off two eggs?^I'll water the crops before noon.";
    public const string Practice=Lines;
    private readonly Artwork art;
    public readonly int X,Y,W,Scale;
    public readonly Page Sheet;
    public readonly int DefaultIndex;
    public int Height=>Scale*18;
    public Sample(Artwork art,Lexicon lex,int w,int h)
    {
        this.art=art;
        Scale=w>=715?3:w>=490?2:1;
        W=System.Math.Min(784,w-16);
        X=(w-W)/2;
        Y=System.Math.Clamp((h-178)/2+69,145,System.Math.Max(145,h-196));
        Sheet=new Page(Lines,X+30,Y+55,W-60,this,lex);
        DefaultIndex=Sheet.Marks.FindIndex(m=>m.Start==Lines.IndexOf("drop",System.StringComparison.Ordinal));
    }
    public float Step(string s,int i)=>art.Length(s[i].ToString(),Scale);
    public bool Wrap(string s,int i,int x,int width)=>false;
    public void Show(IBlit b,string label)
    {
        Artwork.Frame(b,X,Y,W,72+2*Height);
        art.Text(b,"DewWords",X+30,Y+20,2,0x385a25);
        int size=art.Length(label,2)<W-195?2:1;
        art.Text(b,label,X+W-30-art.Length(label,size),Y+21,size,0x79401c);
        art.Text(b,"Could you drop off two eggs?",X+30,Y+55,Scale);
        art.Text(b,"I'll water the crops before noon.",X+30,Y+55+Height,Scale);
    }
}
