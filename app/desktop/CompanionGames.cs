using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Input;
using System.Windows.Threading;

// Both tables live with the conversation. A single timer gives the other
// player a turn only while the selected table is actually on screen.
internal sealed partial class CompanionGames:Grid {
 const string Wine="#874456",Teal="#357D7A",Ink="#603C47",Quiet="#866968";
 readonly Random random=new Random();
 readonly DispatcherTimer reply=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(460)};
 Button[] cells;
 readonly Button[] take=new Button[3];
 readonly UniformGrid stones=new UniformGrid{Columns=3,Rows=3,IsHitTestVisible=false};
 readonly FrameworkElement[] blocks=new FrameworkElement[15];
 int dimension=4;
 int[] marks=new int[16],otherMarks=new int[9];
 bool otherThinking,otherFinished;
 string otherLine="你先手，横、竖或斜着连成三个就赢。";
 Button switchSize;
 int step{get{return 240/dimension;}}
 readonly bool[] thinking=new bool[2],finished=new bool[2];
 readonly string[] lines={"你先手，横、竖或斜着连成三个就赢。","每次拿 1 到 3 块，拿到最后一块就赢。"};
 readonly TextBlock caption=Theme.Text("",13,Ink,true),count=Theme.Text("",12,Quiet,true);
 readonly Grid board=new Grid{Width=240,Height=240};
 readonly Grid sky=new Grid{Width=276,Height=146};
 readonly Grid[] tables={new Grid(),new Grid()};
 readonly Button again;
 readonly StackPanel players=Across();
 int mode,left=15;
 Line strike;
 int[][] triples;
 static int[][] WinningLines(int n){
   var list=new System.Collections.Generic.List<int[]>();
   for(int y=0;y<n;y++)for(int x=0;x<n;x++){
     int i=x+y*n;
     if(x+2<n)list.Add(new[]{i,i+1,i+2});
     if(y+2>=n)continue;
     list.Add(new[]{i,i+n,i+2*n});
     if(x+2<n)list.Add(new[]{i,i+n+1,i+2*n+2});
     if(x>=2)list.Add(new[]{i,i+n-1,i+2*n-2});
   }
   return list.ToArray();
 }
 static StackPanel Across(){return new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};}
 static Button Link(string icon,string name,Action action){
   var row=Across();row.HorizontalAlignment=HorizontalAlignment.Center;
   if(icon!=null)row.Children.Add(Theme.Icon(icon,15,Wine));
   var text=Theme.Text(name,13,Wine,true);
   if(icon!=null)text.Margin=new Thickness(5,0,0,0);
   row.Children.Add(text);
   var button=Theme.Button(row,name,Brushes.Transparent,6,action);
   button.Width=68;button.Height=32;return button;
 }
 static Path Art(string data,string stroke,double width,string fill=null){
   return new Path{Data=Geometry.Parse(data),Stroke=stroke==null?null:Theme.Ink(stroke),StrokeThickness=width,
     StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
     Fill=fill==null?null:Theme.Ink(fill),IsHitTestVisible=false};
 }
 static FrameworkElement Mark(int side,double size){
   var tile=new Grid{Width=48,Height=48};
   if(side==1){
     tile.Children.Add(Art("M24,3 L45,24 24,45 3,24 Z",Wine,3.3,"#15A94F61"));
     tile.Children.Add(Art("M24,15 L33,24 24,33 15,24 Z",Wine,1.8));
   }else{
     tile.Children.Add(Art("M43,24 A19,19 0 1 1 5,24 A19,19 0 1 1 43,24",Teal,3.6,"#141C8981"));
     tile.Children.Add(Art("M24,13 A11,11 0 0 1 35,24",Teal,2.2));
   }
   return new Viewbox{Child=tile,Width=size,Height=size};
 }
 internal CompanionGames(Action back,Func<Grid> layer,Action start){
   pickerLayer=layer;startGame=start;exitPicker=back;
   RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
   RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
   RowDefinitions.Add(new RowDefinition());
   RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
   BuildPicker(back);
   caption.Margin=new Thickness(3,11,0,0);caption.TextWrapping=TextWrapping.Wrap;
   SetRow(caption,1);Children.Add(caption);
   foreach(var table in tables){SetRow(table,2);Children.Add(table);table.Margin=new Thickness(0,9,0,8);}
   SetRow(foot,3);Children.Add(foot);
   again=Link("rescan","重来",Restart);DockPanel.SetDock(again,Dock.Right);foot.Children.Add(again);
   players.Margin=new Thickness(3,0,0,0);
   players.Children.Add(Mark(1,15));players.Children.Add(new TextBlock{Text="你",Foreground=Theme.Ink(Wine),Margin=new Thickness(5,0,18,0),VerticalAlignment=VerticalAlignment.Center});
   players.Children.Add(Mark(2,15));var name=Theme.Text("莉莉娅丝",12,Teal,true);name.Margin=new Thickness(5,0,0,0);players.Children.Add(name);
   foot.Children.Add(players);count.Margin=new Thickness(4,0,0,0);foot.Children.Add(count);
   tables[0].Children.Add(new Viewbox{Child=board,MaxWidth=314,MaxHeight=314});
   switchSize=Link(null,"",ChangeSize);switchSize.Width=84;switchSize.Height=28;
   switchSize.Background=Theme.Ink("#F6E9E1");gameHeader.Children.Add(switchSize);
   BuildBoard();BuildCloud();
   reply.Tick+=(s,e)=>Reply();
   IsVisibleChanged+=(s,e)=>{
     if(!IsVisible){reply.Stop();StopRemark();}
     else Schedule();
   };
 }
 void ChangeSize(){
   reply.Stop();StopRemark();
   var current=marks;marks=otherMarks;otherMarks=current;
   bool wait=thinking[0],done=finished[0];string old=lines[0];
   thinking[0]=otherThinking;finished[0]=otherFinished;lines[0]=otherLine;
   otherThinking=wait;otherFinished=done;otherLine=old;
   dimension=dimension==4?3:4;
   BuildBoard();Refresh();Schedule();Atmosphere.Reveal(board);
 }
 void BuildBoard(){
   var label=Theme.Text(dimension+" × "+dimension+"   ⇄",12,Wine,true);
   label.HorizontalAlignment=HorizontalAlignment.Center;switchSize.Content=label;
   switchSize.ToolTip="切换至 "+(7-dimension)+" × "+(7-dimension)+" 棋盘，两个棋局分别保留";
   AutomationProperties.SetName(switchSize,(string)switchSize.ToolTip);
   board.Children.Clear();stones.Children.Clear();strike=null;
   triples=WinningLines(dimension);cells=new Button[marks.Length];
   for(int n=step;n<240;n+=step)
     board.Children.Add(Art("M"+n+",8 V232 M8,"+n+" H232","#D7BEB2",1.25));
   board.Children.Add(Art("M4,21 V13 L13,4 H21 M219,4 H227 L236,13 V21 M236,219 V227 L227,236 H219 M21,236 H13 L4,227 V219",Wine,1.6));
   var grid=new UniformGrid{Columns=dimension,Rows=dimension};board.Children.Add(grid);
   stones.Columns=stones.Rows=dimension;
   // Keep the stones separate from the disabled button's faded template.
   board.Children.Add(stones);
   for(int i=0;i<cells.Length;i++){
     int p=i;
     var b=cells[i]=Theme.Button(new Grid(),CellName(p),Brushes.Transparent,9,()=>Move(p));
     b.Margin=new Thickness(4);grid.Children.Add(b);
     stones.Children.Add(new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center,Focusable=false});
     if(marks[i]!=0)Stone(i,marks[i],false);
   }
   for(int x=step;x<240;x+=step)for(int y=step;y<240;y+=step){
     var gem=Art("M0,-4 L4,0 0,4 -4,0 Z",null,0,"#C08B70");
     gem.RenderTransform=new TranslateTransform(x,y);board.Children.Add(gem);
   }
   if(finished[0]){var t=Win(1)??Win(2);if(t!=null)Connect(t,marks[t[0]]==1);}
 }
 string CellName(int i){return "第"+(i/dimension+1)+"行，第"+(i%dimension+1)+"列";}
 void BuildCloud(){
   var panel=new DockPanel{LastChildFill=true};tables[1].Children.Add(panel);
   var keys=new UniformGrid{Columns=3,Height=38,MaxWidth=320};DockPanel.SetDock(keys,Dock.Bottom);panel.Children.Add(keys);
   for(int i=0;i<3;i++){
     int n=i+1;
     var text=Theme.Text("拿 "+n+" 块",13,Wine,true);text.HorizontalAlignment=HorizontalAlignment.Center;
     var b=take[i]=Theme.Button(text,text.Text,Theme.Ink("#F6E9E1"),7,()=>Move(n));
     b.Margin=new Thickness(4,0,4,0);keys.Children.Add(b);
   }
   panel.Children.Add(new Viewbox{Child=sky,MaxWidth=350,Margin=new Thickness(0,0,0,5)});
   sky.Children.Add(Art("M4,118 H30 L42,130 H224 L236,118 H272 M65,138 H173 M181,138 H198","#D8BBAA",1));
   sky.Children.Add(Art("M32,12 L36,22 46,26 36,30 32,40 28,30 18,26 28,22 Z M238,22 L241,29 248,32 241,35 238,42 235,35 228,32 235,29 Z","#BC8265",1.4));
   for(int i=0;i<15;i++){
     int r=i<7?0:i<13?1:2,col=i<7?i:i<13?i-7:i-11;
     var cube=new Grid{Width=32,Height=36,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
        Margin=new Thickness(20+34*col,82-r*33,0,0)};
     cube.Children.Add(Art("M1,9 L16,1 31,9 16,17 Z","#BD8D7F",1.15,"#FFFEFD"));
     cube.Children.Add(Art("M1,9 L16,17 V35 L1,27 Z","#BD8D7F",1.15,"#F3D9CE"));
     cube.Children.Add(Art("M31,9 L16,17 V35 L31,27 Z","#8B9993",1.15,"#C1DEDB"));
     blocks[i]=cube;sky.Children.Add(cube);
   }
 }
 void Select(int index){
   reply.Stop();mode=index;
   HidePicker();startGame();
   gameHeader.Visibility=caption.Visibility=foot.Visibility=Visibility.Visible;
   switchSize.Visibility=mode==0?Visibility.Visible:Visibility.Collapsed;
   title.Text=names[index];
   for(int i=0;i<tables.Length;i++)tables[i].Visibility=mode==i?Visibility.Visible:Visibility.Collapsed;
   players.Visibility=index==0?Visibility.Visible:Visibility.Collapsed;
   count.Visibility=index==1?Visibility.Visible:Visibility.Collapsed;
   if(finished[mode]){Restart();return;}
   Refresh();Schedule();
   if(IsVisible){Atmosphere.Enter(tables[mode]);Atmosphere.Reveal(caption);FocusBoard();}
 }
 void Schedule(){if(IsVisible&&!Choosing&&thinking[mode])reply.Start();}
 void Refresh(){
   caption.Text=lines[mode];again.ToolTip=finished[mode]?"再来一局":"重新开始";
   bool free=!thinking[mode]&&!finished[mode];
   if(mode==0){
     for(int i=0;i<cells.Length;i++)cells[i].IsEnabled=free&&marks[i]==0;
   }else{
     count.Text="还剩 "+left+" 块云";
     for(int i=0;i<3;i++){take[i].IsEnabled=free&&i<left;take[i].Opacity=take[i].IsEnabled?1:.5;}
   }
 }
 internal void FocusBoard(){
   if(Choosing){picker.Focus();return;}
   var next=(mode==0?cells:take).FirstOrDefault(b=>b.IsEnabled);
   (next??again).Focus();
 }
 void Restart(){
   reply.Stop();StopRemark();thinking[mode]=finished[mode]=false;
   if(mode==0){
     if(strike!=null){board.Children.Remove(strike);strike=null;}
     for(int i=0;i<cells.Length;i++){
       marks[i]=0;((ContentControl)stones.Children[i]).Content=null;
       AutomationProperties.SetName(cells[i],CellName(i));
     }
     lines[0]="你先手，横、竖或斜着连成三个就赢。";
   }else{
     left=blocks.Length;lines[1]="每次拿 1 到 3 块，拿到最后一块就赢。";
     foreach(var cube in blocks){
       cube.BeginAnimation(OpacityProperty,null);cube.Opacity=1;cube.RenderTransform=Transform.Identity;
     }
   }
   Refresh();Atmosphere.Enter(tables[mode]);FocusBoard();
 }
 int[] Win(int owner){return triples.FirstOrDefault(t=>marks[t[0]]==owner&&marks[t[1]]==owner&&marks[t[2]]==owner);}
 int ChooseCell(){
   var free=Enumerable.Range(0,marks.Length).Where(i=>marks[i]==0).ToArray();
   // Finish a line first, then block an immediate loss. Vary the opening
   // and prefer moves that threaten two lines, leaving forks beatable.
   foreach(int side in new[]{2,1})foreach(int i in free){
     marks[i]=side;bool win=Win(side)!=null;marks[i]=0;if(win)return i;
   }
   if(free.Length==marks.Length-1)return free[random.Next(free.Length)];
   return free.OrderByDescending(i=>triples.Count(t=>t.Contains(i)&&!t.Any(j=>marks[j]==1))+
     triples.Count(t=>t.Contains(i)&&t.Any(j=>marks[j]==2)&&!t.Any(j=>marks[j]==1))*2)
     .ThenBy(i=>random.Next()).First();
 }
 void Move(int value){
   if(!IsVisible||Choosing||finished[mode]||thinking[mode])return;
   if(mode==0?(value<0||value>=marks.Length||marks[value]!=0):(value<1||value>3||value>left))return;
   Apply(value,1);
   if(!finished[mode]){thinking[mode]=true;lines[mode]="莉莉娅丝的回合";}
   Refresh();Schedule();
 }
 void Reply(){
   reply.Stop();
   if(!IsVisible||Choosing||!thinking[mode])return;
   thinking[mode]=false;
   if(mode==0)Apply(ChooseCell(),2);
   else{
     int best=left%4;
     int n=best>0&&(left<=7||random.Next(4)!=0)?best:random.Next(1,Math.Min(left,3)+1);
     Apply(n,2);
   }
   if(!finished[mode])Atmosphere.Play("tap");
   Refresh();if(IsKeyboardFocusWithin||Keyboard.FocusedElement==null)FocusBoard();
 }
 void Stone(int value,int side,bool animate){
     var symbol=Mark(side,step*.54);((ContentControl)stones.Children[value]).Content=symbol;
     AutomationProperties.SetName(cells[value],CellName(value)+(side==1?"，你的菱形":"，莉莉娅丝的圆环"));
     if(!animate)return;
     var scale=new ScaleTransform();symbol.RenderTransformOrigin=new Point(.5,.5);symbol.RenderTransform=scale;
     Atmosphere.Tween(scale,ScaleTransform.ScaleXProperty,1,155,.58);
     Atmosphere.Tween(scale,ScaleTransform.ScaleYProperty,1,155,.58);
 }
 void Connect(int[] t,bool mine){
   strike=new Line{X1=step*(.5+t[0]%dimension),Y1=step*(.5+t[0]/dimension),X2=step*(.5+t[2]%dimension),Y2=step*(.5+t[2]/dimension),
      Stroke=Theme.Ink(mine?Wine:Teal),StrokeThickness=3,Opacity=.58,IsHitTestVisible=false};
   board.Children.Add(strike);
 }
 void Apply(int value,int side){
   bool mine=side==1;
   if(mode==0){
     marks[value]=side;Stone(value,side,true);
     var t=Win(side);
     if(t!=null){
       Connect(t,mine);finished[0]=true;
       lines[0]=mine?"你赢了":"莉莉娅丝获胜";
     }else if(!marks.Contains(0)){finished[0]=true;lines[0]="平局";}
     else lines[0]="你的回合";
   }else{
     for(int i=0;i<value;i++){
       var cube=blocks[--left];
       var drift=new TranslateTransform();cube.RenderTransform=drift;
       Atmosphere.Tween(drift,TranslateTransform.YProperty,-10,160+i*30,0);
       if(Atmosphere.Still)cube.Opacity=0;
       else cube.BeginAnimation(OpacityProperty,new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(160+i*30)));
     }
     finished[1]=left==0;
     lines[1]=left==0?(mine?"你赢了":"莉莉娅丝获胜"):"莉莉娅丝拿了 "+value+" 块  ·  你的回合";
   }
   if(finished[mode]){
     Atmosphere.Play("done");
     Remark(mine,mode==0&&strike==null);
   }
 }
 // Only a completed round can prompt a line. Opening the picker, waiting
 // for a move and switching games are always silent.
 readonly System.Diagnostics.Stopwatch session=System.Diagnostics.Stopwatch.StartNew();
 double nextLine;
 int quietRounds;
 bool speakingLine;
 void StopRemark(){
   if(speakingLine){speakingLine=false;VoiceOutput.Stop();}
 }
 void Remark(bool mine,bool draw){
   if(!IsVisible||Choosing)return;
   if(quietRounds>0){quietRounds--;return;}
   if(session.Elapsed.TotalSeconds<nextLine)return;
   nextLine=session.Elapsed.TotalSeconds+35;quietRounds=random.Next(1,3);
   string cn,en,ja;
   if(draw){
     cn="连最后一格都没浪费呢。";en="We used every last square.";ja="最後のひとマスまで、使っちゃったね。";
   }else if(mode==1&&mine){
     cn="最后一块云，送给你。";en="That last little cloud is yours.";ja="最後の雲、きみにあげる。";
   }else if(mode==1){
     cn="这朵云，要存档吗？";en="Shall we save this cloud?";ja="この雲、セーブしておく？";
   }else if(mine){
     cn="这一步，我没想到呢。";en="I didn't see that coming.";ja="その手は、読めなかったな。";
   }else{
     cn="偷偷连起来了。";en="Three in a row. Just like that.";ja="こっそり、三つつながったよ。";
   }
   lines[mode]+="  ·  "+cn;
   if(!VoiceOutput.Auto||Atmosphere.Quiet||VoiceOutput.Playing)return;
#if TEST
   if(!checkVoice)return;
#endif
   speakingLine=true;
   VoiceOutput.Speak(VoiceOutput.English?en:ja,delegate{},true);
 }
#if TEST
 bool checkVoice;
 internal async System.Threading.Tasks.Task CheckRemarks(){
   if(!Environment.GetCommandLineArgs().Contains("--game-voice"))return;
   bool oldQuiet=Atmosphere.Quiet,auto=VoiceOutput.Auto,english=VoiceOutput.English;
   try{
     checkVoice=true;
     foreach(bool en in new[]{false,true}){
       if(en&&!EnglishSpeech.Ready)continue;
       Atmosphere.Quiet=false;VoiceOutput.Choose(en,true);quietRounds=0;nextLine=0;
       Remark(true,false);
       for(int i=0;i<700&&VoiceOutput.Playing&&LipTrack.Value<.08;i++)await System.Threading.Tasks.Task.Delay(25);
       if(LipTrack.Value<.08)throw new Exception("No game speech "+VoiceOutput.Language);
       StopRemark();
       if(VoiceOutput.Playing||LipTrack.Value>0)throw new Exception("Speech after exit");
       Remark(false,false);quietRounds=0;Remark(true,false);
       if(VoiceOutput.Playing)throw new Exception("Remark cooldown");
       nextLine=0;Atmosphere.Quiet=true;Remark(true,false);
       if(VoiceOutput.Playing)throw new Exception("Muted remark");
       nextLine=0;quietRounds=0;Atmosphere.Quiet=false;VoiceOutput.Choose(en,false);Remark(false,false);
       if(VoiceOutput.Playing)throw new Exception("Auto-off remark");
       Console.WriteLine("PASS "+VoiceOutput.Language+" game voice, lip activity, stop, cooldown, mute and auto-off");
     }
   }finally{checkVoice=false;VoiceOutput.Choose(english,auto);Atmosphere.Quiet=oldQuiet;Restart();}
 }
 static void Press(Button b){b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));}
 internal void CheckRound(Grid host,string dir,string label,Grid surface){
   if(!Choosing||reply.IsEnabled||cards.Count!=tables.Length)throw new Exception("Missing game choice");
   if(label=="saved")CheckBalance();
   if(surface!=null){
     Dispatcher.Invoke(DispatcherPriority.Background,new Action(()=>{}));
     host.UpdateLayout();
     if(slots!=2||cards[1].ActualHeight<245||cards[0].ActualWidth>=cards[0].ActualHeight)
       throw new Exception("Game card bounds "+label+" "+cards[0].RenderSize);
     Desk.Snapshot(surface,dir,"cards-"+label);
   }
   MovePickerTest(Key.D,1);MovePickerTest(Key.Left,0);MovePickerTest(Key.Right,1);MovePickerTest(Key.A,0);
   MovePickerTest(Key.Enter,0);Press(again);Press(cells[0]);Press(cells[2]);
   if(!thinking[0]||marks[2]!=0)throw new Exception("Double move");
   ShowPicker();Reply();Press(cards[1]);Reply();
   if(marks.Count(x=>x!=0)!=1||reply.IsEnabled)throw new Exception("Switched board moved");
   ShowPicker();Press(cards[0]);Reply();
   if(marks.Count(x=>x==2)!=1)throw new Exception("Invalid reply");
   if(dimension!=4||triples.Length!=24)throw new Exception("4x4 lines");
   var before=(int[])marks.Clone();
   Press(switchSize);
   if(dimension!=3||triples.Length!=8||marks.Any(x=>x!=0))throw new Exception("Classic board");
   Press(cells[3]);Press(switchSize);
   if(!marks.SequenceEqual(before)||reply.IsEnabled)throw new Exception("Board state leaked");
   Press(switchSize);Reply();
   if(marks.Count(x=>x!=0)!=2)throw new Exception("Classic response lost");
   Press(again);Press(switchSize);
   host.UpdateLayout();
   if(board.ActualWidth<=0||board.TranslatePoint(new Point(240,240),host).Y>again.TranslatePoint(new Point(),host).Y+1||
      again.TranslatePoint(new Point(again.ActualWidth,again.ActualHeight),host).Y>host.ActualHeight+1)
     throw new Exception("Game overflow "+label);
   if(surface!=null){
     Dispatcher.Invoke(DispatcherPriority.Background,new Action(()=>{}));
     Desk.Snapshot(surface,dir,"match-"+label);
   }
   while(!finished[0]){Move(Array.IndexOf(marks,0));Reply();}
   Press(again);Apply(0,1);Apply(4,2);Apply(1,1);
   if(ChooseCell()!=2)throw new Exception("Missing defensive move");
   Apply(2,1);
   if(!finished[0]||strike==null)throw new Exception("Undetected win");
   Press(again);ShowPicker();Press(cards[1]);Press(again);host.UpdateLayout();
   if(surface!=null){
     Dispatcher.Invoke(DispatcherPriority.Background,new Action(()=>{}));
     Desk.Snapshot(surface,dir,"cloud-"+label);
   }
   if(take[2].TranslatePoint(new Point(take[2].ActualWidth,take[2].ActualHeight),host).Y>again.TranslatePoint(new Point(),host).Y+1)
     throw new Exception("Cloud controls overlap "+label);
   while(!finished[1]){Press(take[Math.Min(3,left)-1]);Reply();}
   if(left!=0||thinking[1])throw new Exception("Broken cloud ending");
   Press(again);Press(take[1]);Reply();Refresh();
 }
 internal void CheckResume(){
   if(!Choosing||flags[1].Text!="继续")throw new Exception("Missing game resume flag");
   Press(cards[1]);
   if(mode!=1||left<10||left>12||thinking[1])throw new Exception("Game did not resume");
   Press(again);ShowPicker();Press(cards[0]);
 }
 void CheckBalance(){
   var original=marks;var size=dimension;var lines=triples;var dice=new Random(379);
   foreach(int n in new[]{3,4}){
     var results=new int[3];dimension=n;triples=WinningLines(n);
     for(int game=0;game<500;game++){
       marks=new int[n*n];int outcome=0;
       for(int ply=0;ply<marks.Length;ply++){
         int side=ply%2+1;
         int move=-1;
         if(side==2)move=ChooseCell();
         else{
           // Simulate a player who takes wins, blocks two-in-a-row and
           // otherwise chooses a square without looking ahead.
           var free=Enumerable.Range(0,marks.Length).Where(j=>marks[j]==0).OrderBy(j=>dice.Next()).ToArray();
           foreach(int goal in new[]{1,2}){
             foreach(int j in free){
               marks[j]=goal;bool win=Win(goal)!=null;marks[j]=0;
               if(win){move=j;break;}
             }
             if(move>=0)break;
           }
           if(move<0)move=free[0];
         }
         if(move<0||move>=marks.Length||marks[move]!=0)throw new Exception("Illegal move");
         marks[move]=side;
         if(Win(side)!=null){outcome=side;break;}
       }
       results[outcome]++;
     }
     Console.WriteLine("PASS "+n+"x"+n+" 500 tactical games, player "+results[1]+", Lilias "+results[2]+", draws "+results[0]);
     if(n==4&&(results[1]==0||results[2]==0))throw new Exception("Unbalanced 4x4");
   }
   marks=original;dimension=size;triples=lines;
 }
 void MovePickerTest(Key key,int expected){
   int last=chosen;
   var e=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(picker),Environment.TickCount,key){RoutedEvent=Keyboard.PreviewKeyDownEvent};
   picker.RaiseEvent(e);
   if(!e.Handled||chosen!=(key==Key.Enter?last:(last+expected*2-1+cards.Count)%cards.Count)||Choosing==(key==Key.Enter))
     throw new Exception("Selector did not handle "+key);
 }
 internal async System.Threading.Tasks.Task CheckEntrance(){
   Func<int,Grid> panel=i=>(Grid)((Viewbox)cards[i].Content).Child;
   if(!Choosing||panel(0).Clip==null||panel(1).Clip==null)throw new Exception("Missing game reveal");
   bool stagger=false;
   for(int i=0;i<65&&panel(1).Clip!=null;i++){
     await System.Threading.Tasks.Task.Delay(16);
     var a=panel(0).Clip;var b=panel(1).Clip;
     if(a!=null&&b!=null&&a.Bounds.Right>b.Bounds.Right)stagger=true;
   }
   if(!stagger)throw new Exception("Missing staggered card movement");
   if(panel(0).Clip!=null||panel(1).Clip!=null)throw new Exception("Cards did not fully reveal");
   Console.WriteLine("PASS diagonal card masks, staggered entry and clean completion");
 }
 internal void CheckLayer(Grid root){
   if(!Choosing||picker.Opacity!=1||slots!=2)throw new Exception("Picker did not appear");
   foreach(var control in new[]{cards[0],cards[1],prev,next,launch}){
     var center=control.TranslatePoint(new Point(control.ActualWidth*.5,control.ActualHeight*.5),root);
     var hit=root.InputHitTest(center) as DependencyObject;
     if(hit==null||hit!=control&&!control.IsAncestorOf(hit))throw new Exception("Covered game control "+control.ToolTip);
   }
   MovePickerTest(Key.Right,1);
 }
 internal bool WaitingForReply{get{return thinking[0];}}
 internal void StartTimerTest(){Press(cards[0]);Press(again);Press(cells[4]);}
 internal void ContinueTimerTest(){Press(cards[0]);}
 internal void CheckReply(){
   if(WaitingForReply||marks.Count(x=>x!=0)!=2||marks[4]!=1)throw new Exception("Reply count");
   Press(again);
 }
#endif
}
