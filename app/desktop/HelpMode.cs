using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;

internal partial class Quick {
 bool guiding;
 Button helpButton;
 Border guideCard;
 TextBlock guideTitle,guideText;
 static readonly Dictionary<string,string> tips=new Dictionary<string,string>{
   {"home","滚轮或 W / S 切换，回车打开。点角色提问。点下方桌宠可让莉莉娅丝留在桌面，右键返回。按 Tab 打开全部工具。"},
   {"chat","回车发送，＋ 开新对话。点语言按钮选择英语、日语或关闭朗读，三角按钮重播最近的回复。点输入框旁的「小游戏」一起玩，点角色右下角的「信息」查看个人介绍。右键点空白处收起。"},
   {"PlayerDial","点击唱片展开或收起播放器。点歌名选曲，左右箭头切歌，中间按钮暂停或播放。右键可调节音量。"},
   {"ProfileDial","在个人信息和问答间切换。点「问答」、按 Esc 或单击右键都能回到原对话。"},
   {"all","在「应用」里用方向键选择，回车打开，点 ＋ 固定到首页。按 Ctrl + Tab 切换到「AI 调用」，点工具复制参数查询命令。"},
   {"studio","Ctrl + Enter 进入绘画补图，再按一次回传到本工程。F8 收放侧栏，F5 试运行。"},
   {"paint","Ctrl + Enter 送入角色工作室或回传补图，Ctrl + Shift + P 快速切换。1–8 换笔尖，Shift + 数字选色，右键调笔刷。F4 切换像素显示，F6 笔刷库，F7 色轮，F8 收放侧栏。按 Shift + / 查看全部绘画快捷键。"},
   {"games","点击游戏卡片启动。优先使用对应客户端，独立游戏直接运行。Ctrl + K 搜索，F5 重新扫描。右键可移除或打开卸载入口，移除的游戏可以恢复。"},
   {"ai","选择回消息、润色或翻译等功能。粘贴文本，按 Ctrl + Enter 开始。切换功能时会保留本次草稿。"},
   {"assets","选择图片或 PSD 查看尺寸和图层。完成后打开结果目录查看报告。"},
   {"web","选择网页入口文件，运行后对照桌面与手机截图检查溢出和图片加载。"},
   {"motion","选缓动曲线，调整控制点，观察速度变化。导出数据可供动画程序使用。"},
   {"media","选择视频和需要的帧数，运行后打开结果查看抽帧和时间点。"},
   {"project","选模板，填写新项目名称并指定父目录。已存在的同名目录会保留。"},
   {"backup","选择项目文件夹并指定输出目录。完成后在结果中查看快照文件清单。"},
   {"browse","选择文件，按类型交给相应工具打开。"},
   {"BonesList","点关节查看关联部件，跨关节的部件会出现在两处。点 ＋ 接出子链，再在画布上点两次。"},
   {"DrawChain","依次点根部、中间关节、末端。完成后在右侧勾选跟随它的部件。右键单击取消。"},
   {"PartScroll","点图片或名称框出部件，酒红色标出所属骨链。勾选会绑定到左侧选中的骨链，取消勾选可解绑。点行末箭头改绑。"},
   {"OnlyLinked","只显示当前骨链关联的部件。取消勾选可重新查看所有部件。"},
   {"PartFilter","按部件名或骨链名查找。找不到时先取消「只看已选」。"},
   {"Isolate","暂时只看这条骨链、子链和关联部件。再点一次恢复画布。"},
   {"Layers","选中图层，在画布上拖动网格点。缩小视图时显示的控制点会减少。"},
   {"Targets","先选部件，再从左下方的下拉框指定骨链。正反面配对的图层会一起改绑。"},
   {"Chain","选目标骨链或解除绑定。要增添独立骨链可以切换到骨骼模式。"},
   {"Radius","半径越大，拖动时受影响的相邻网格点越多。"},
   {"Mesh","选图层并拖动控制点，调整当前进度的形状。配对的正反面会一起变形。"},
   {"Bones","展开左侧骨链查看关节。右侧勾选关联部件，拖动关节测试跟随效果。"},
   {"ClipBar","切换动作，或点管理新增、复制及调整单程时长。图层与骨架由所有动作共用。"},
   {"FrameTools","用加号记录当前形状。左右箭头跳到本层网格或当前骨链的相邻关键帧。"},
   {"JointBlend","弯曲时布料被挤压，可提高关节过渡比例，再点应用并试动作。"},
   {"Effects","可叠加呼吸、摆动、漂浮、局部、跟随、轻触和重力。选中发束图层，点「重力」调整回摆。F5 运行当前动作。"},
   {"TryGravity","给发梢一次轻推，观察回摆到静止。灵敏度控制摆幅，周期越长回摆越慢。"},
   {"EffectParts","左右按画面区分。点击缩略图选择部件，按定位部件放大。"},
   {"EffectGuide","金色点为固定点，青色点控制作用位置。局部动作在虚线圈内逐渐衰减。"},
   {"EffectSolo","临时只显示当前部件和相关阴影，运行时恢复完整角色。"},
   {"EffectEnabled","停用当前部件的独立动效，跟随所属骨链的动作保留。"},
   {"ResetEffect","恢复当前部件的初始动效，可撤销。"},
   {"Bind","选择部件和骨链，设置移动与旋转范围。拖动关节检查限制。"},
   {"Run","F5 试运行当前工程。隐藏编辑面板，按 Esc 返回原来的视角和进度。"},
   {"RunBar","点垂放或交叠试单次动作，往返可循环。速度按钮可切换 0.5、1、1.5 或 2 倍速。"},
   {"Timeline","拖动进度条查看两端姿势之间的过渡，在目标位置停下再编辑。"},
   {"EditRest","校准骨链初始位置。完成后退出校准再测试姿势。"},
   {"Clear","清除当前帧对应的编辑，需要恢复时用撤销。"},
   {"Save","保存可继续编辑的角色工程。导出按钮用于保存画面。"},
   {"Stage","滚轮缩放，右键或中键拖动画布平移。单击右键取消当前操作。"},
   {"Play","空格暂停或继续。用顶部的「运行」隐藏编辑区，按 Esc 还原视角。"},
   {"Go","按当前输入执行。完成后用「打开结果」查看生成的文件。"},
   {"Undo","Ctrl + Z 撤销上一次编辑。右键可取消还未完成的操作。"},
   {"Redo","Ctrl + Y 恢复上一次撤销的编辑。"},
   {"Rate","依次切换 1、1.5、2、0.5 倍速。只改变预览速度。"},
   {"Idle","给内置角色添加轻微呼吸和重心移动，退出运行后仍保留原关键帧。"},
   {"Travel","限定根部平移半径，0 表示固定根部。应用后拖动关节检查结果。"},
   {"Pair","把同一画布上的两层成对关联。新笔刷和骨链会联动。"},
   {"Preset","导出兼容旧编辑器的网格 JSON。要保留新增骨链和图层状态，请选另存工程。"},
   {"Fit","让整个工程适应画布，缩放读数回到 100%。"},
   {"Focus","让当前图层、骨链或动效部件居中显示。"},
   {"Upper","恢复工程的默认视角。"},
   {"ZoomBar","以全图为 100%。用 − 和 ＋ 围绕画布中心缩放，也可以把指针移到细节上滚动滚轮。"},
   {"ToBind","打开当前骨链的活动限制。点「应用并试动作」保存本次调整。"},
   {"Example","打开莉莉娅丝的双手交叠案例，或选择本机已有的星澜纯ai 分层原稿。"}
 };
 internal void AttachHelp(Button b){
   helpButton=b;
   b.Content=Theme.Icon("question",19,"#764752");
   var panel=new StackPanel();
   guideTitle=Theme.Text("",14,"#754052",true);guideTitle.TextTrimming=TextTrimming.CharacterEllipsis;
   guideText=Theme.Text("",13,"#4B393D");guideText.TextWrapping=TextWrapping.Wrap;guideText.LineHeight=20;
   guideText.Margin=new Thickness(0,5,0,6);
   panel.Children.Add(guideTitle);panel.Children.Add(guideText);panel.Children.Add(Theme.Text("帮助模式   ·   F1 或 Esc 退出",11,"#936757"));
   guideCard=new Border{Child=panel,Width=302,CornerRadius=new CornerRadius(10),BorderThickness=new Thickness(1),BorderBrush=Theme.Ink("#DAAE99"),
     Background=Theme.Ink("#FCFFFBF6"),Padding=new Thickness(15,11,15,10),Margin=new Thickness(18),IsHitTestVisible=false,
     VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Right,Visibility=Visibility.Collapsed};
   Panel.SetZIndex(guideCard,200);
   PreviewMouseMove+=(s,e)=>{
     if(!guiding)return;
     guideCard.HorizontalAlignment=e.GetPosition(this).X>ActualWidth/2?HorizontalAlignment.Left:HorizontalAlignment.Right;
     Explain(e.OriginalSource as DependencyObject);
   };
   GotKeyboardFocus+=(s,e)=>{if(guiding)Explain(e.OriginalSource as DependencyObject);};
 }
 internal void ToggleHelp(){
   guiding=!guiding;
   if(guideCard.Parent==null)pad.Root.Children.Add(guideCard);
   guideCard.Visibility=guiding?Visibility.Visible:Visibility.Collapsed;
   if(guiding)Atmosphere.Shift(guideCard,0,8,170);
   helpButton.Background=guiding?Theme.Ink("#F4DDCF"):Brushes.Transparent;
   helpButton.ToolTip=guiding?"退出帮助  ·  F1 / Esc":"帮助模式  ·  F1";
   AutomationProperties.SetName(helpButton,(string)helpButton.ToolTip);
   Explain(null);
 }
 void Explain(DependencyObject source){
   if(!guiding)return;
   string area=page=="tools"?tools.Active:page=="home"&&pad.Talking?"chat":page;
   string title=null,key=null;
   for(var p=source;p!=null&&p!=this;p=p is Visual?VisualTreeHelper.GetParent(p):LogicalTreeHelper.GetParent(p)){
     var el=p as FrameworkElement;if(el==null)continue;
     if(String.IsNullOrEmpty(title)){
       title=AutomationProperties.GetName(el);
       if(String.IsNullOrEmpty(title)&&el is ContentControl)title=((ContentControl)el).Content as string;
     }
     if(tips.ContainsKey(el.Name)){key=el.Name;break;}
   }
   if(key==null)key=area;
   if(String.IsNullOrEmpty(title))title=key=="ZoomBar"?"画布缩放":key=="Stage"?"画布操作":key=="PartScroll"?"关联部件":key=="BonesList"?"骨链与关节":"把鼠标移到想了解的控件上";
   string detail=tips[key];
   if(key=="Stage"&&studio!=null)detail=studio.StageGuide+"\n"+detail;
   if(guideTitle.Text!=title)guideTitle.Text=title;
   if(guideText.Text!=detail)guideText.Text=detail;
 }
#if TEST
 void CheckHelp(){
    if(!Pins.Normalize(new[]{"mesh","ai","pet","animate","bones","chat","studio","games","mini","paint"}).SequenceEqual(new[]{"studio","ai","games","paint"}))throw new Exception("legacy pins");
    SendKey(Key.F1);pad.TestDismiss();
    Navigate("all",null);if(!guiding||guideText.Text!=tips["all"])throw new Exception("Help navigation");
    SendKey(Key.Escape);if(guiding||page!="all")throw new Exception("Help dismissal");
    Back();Console.WriteLine("PASS help toggle, pins and chat dismissal");
 }
#endif
}
internal sealed partial class Studio {
 internal string StageGuide{get{return running?(Bloom?"移动鼠标引导视线。点角色让头发摆动，按 B 眨眼。Esc 返回编辑。":"运行预览中，按 Esc 返回编辑。"):info==null?"打开工程开始编辑。":Drawing?L("DrawHint").Text:L("Tip").Text;}}
}
