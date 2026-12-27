<img src="docs/yanzi.png" width="96" alt="">

# 燕子 yanzi

燕子是停在 Windows 任务栏上的一只小鸟。你说一句话，它在这台电脑上把事办好，或者把答案告诉你。

> 这份报价单有没有坑？

> 把下载文件夹收拾一下

> 给我讲讲屏幕上这道题

> 陪我下一盘五子棋

> 标给我看，在哪里改密码

> 把 D:\考勤\十一月.xlsx 里每个人的迟到次数算出来，存成 D:\考勤\迟到.csv，表头是 姓名,次数

- 说死了的，它照着做；没说死的，它自己想怎么做最合适。一听就明白的，不问模型，按下回车就动手。
- 没有倒计时。还有进展就一直做，走不通了告诉你卡在哪。做到一半可以打断、插一件急的、说「回到刚才的任务」。
- 只在缺你才知道的事、要你动手、收不回来的时候问你，问题就停在要你动手的地方。
- 日期、金额、合计由程序先算好；它替你写的话，编出来的经历和承诺会被拦下来。
- 它动过的文件，点一下「还原」全部回到原样。你动鼠标键盘它就让开，连按两次 Esc 它就停。
- 接任何兼容 OpenAI 接口的模型网关：大模型想和检查，快模型看屏幕。
- 做 Word、Excel、PPT，画图表，拆合 PDF，裁图片加字，剪视频、配字幕，听录音，认和做二维码，到点提醒，都不用装别的软件。算数和改表由它写的一小段代码来做，在没有文件和网络的地方跑。
- 答案给你以后，它再拿着原始资料从头核对一遍，连同它存下的文件里写的，发现自己写错了就当场改过来。
- 陪你玩网页小游戏：当对手，和你轮着走，只给提示，或者替你玩。棋盘由程序自己看，不用一步一步问模型。
- 讲数学题：一步一页，有公式有图，讲完出一道题让你试。算式先由程序验算，错了退回去重写，讲的时候整篇再核对一遍。
- 直接在你的屏幕上圈出来、画箭头、编上号，画面一变就自己擦掉。
- 做完只留下你要的东西：路上开的窗口关掉，中间文件进回收站，你自己开的和没存的不碰。
- 一个 3 MB 的 exe，没有第三方依赖。

**[架构和技术特点](docs/architecture.md)** · [使用说明](使用说明.txt)

现在是 1.3.1。搜东西会先在后台挑过，再打开一个好的给你看；讲题边讲边核对。17 句话试下来，第一遍做好 7 句，改完都做好了。1.3 加了玩游戏、讲题、标画面和收尾，这四样用真的模型和公开网页试过 23 道题，第一遍做好 6 道，照着错处改完再跑的结果在架构文档里；没见过的网页还会出错。速度是 1.1 量的：一句话的小事平均 0.7 秒做完（1.0 是 5.4 秒）；第一次见、要问模型的事，用时少了三到四成。第一次见的麻烦事，三件里大约做对两件。它说「做好了」也可能是错的，不要拿它做收不回来的大事，也不要用在只有一份的文件上。

## 编译

要 64 位的 Windows 11 或 Windows Server 2025。用系统自带的编译器，不用装别的东西：

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

编好的 `yanzi.exe` 在同一个文件夹。双击打开，把网关地址和密钥贴进小鸟身边的卡片，就可以说第一件事了。

## 检查

改了代码，先编译再跑一遍。不用模型，不用联网，也不动你的屏幕：

```powershell
powershell -ExecutionPolicy Bypass -File tests\all.ps1
```

## 数据去了哪里

- 做任务时，屏幕画面、你选中的字和它读到的文件，发给你填的那个网关，不发给别处。
- 它上网查资料时，搜索的词同时发给搜狗、360 和必应，搜到的前几个网页由这台电脑直接去读，没有打开给你看的也读过。找视频去 B 站，买东西去什么值得买，看电影去豆瓣，找高考数学题先看 app.xixi-ai.com 的题库。
- 密钥由 Windows 加密，存在程序文件夹的 `key.bin`，只有这个账号打得开。
- 每次任务的画面和步骤记在 `runs`，改动前的文件留在 `undo`，提醒记在 `later.txt`，里面可能有你的内容，发给别人之前先看一眼。
- 开发时可以用环境变量 `WUYING_AI_URL` 和 `WUYING_AI_KEY` 代替设置。燕子打开的程序会继承它们，多人共用的机器上不要这样用。

## 许可证

[MIT](LICENSE)

## In English

yanzi ("swallow") is a computer-use agent for Windows that lives as a small bird on the taskbar. Say what you want in a sentence: errands that are spelled out are carried out as fast as the machine allows, and open-ended ones ("is there a catch in this quote?", "tidy up my downloads") are thought through, with questions only when something is yours to decide or to do. Simple wishes and errands it has done before run without asking a model at all. There is no time limit: it goes on as long as it gets anywhere, and can be interrupted, put aside and picked up again in plain words. It reads the screen through the accessibility interface, lets the model write short action lines that run while the next one is still being written, does all copying and arithmetic itself, checks dates, sums and trips before the model sees them, and can put back every file it touched. It works with any OpenAI-compatible gateway, builds with the C# compiler that ships with Windows, and has no dependencies. The interface and the prompts are in Chinese; the code comments are in English. MIT licensed.
