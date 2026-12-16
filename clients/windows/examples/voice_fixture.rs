//! Developer-only desktop bridge fixture. No Windows backends or real input.
use freefall_client_core::{fakes,runner::{self,FAKE_TARGET,RunHooks}};
use std::io::Read;
use freefall_client_core::{backend::{Capture,Frame},privacy::{CapturePlan,WindowInfo},protocol::DisplayInfo,plan::PlannedEvent};
use std::{cell::RefCell,rc::Rc};

struct ChangingCanvas {
    base:Box<dyn Capture>,
    events:Rc<RefCell<Vec<(freefall_client_core::protocol::Mode,PlannedEvent)>>>,
    stage:Rc<RefCell<usize>>,
}
impl Capture for ChangingCanvas {
    fn displays(&self)->Vec<DisplayInfo>{self.base.displays()}
    fn display_bounds(&self,d:u32)->Option<[f64;4]>{self.base.display_bounds(d)}
    fn windows(&self)->Vec<WindowInfo>{self.base.windows()}
    fn grab(&mut self,d:u32,plan:&CapturePlan)->Result<Frame,String>{
        let mut frame=self.base.grab(d,plan)?;
        let [left,top,w,h]=plan.region;
        let (mut x,mut y)=(0.,0.);
        let mut step=0;
        for (_,ev) in self.events.borrow().iter(){
            match ev {
                PlannedEvent::MouseMove{x:a,y:b}=>{x=(a-left)*1280./w;y=(b-top)*800./h;},
                PlannedEvent::MouseDown{..} if (300.0..500.0).contains(&y)=>{
                    if (step==0&&(140.0..460.0).contains(&x))||(step==1&&(820.0..1140.0).contains(&x)){step+=1;}
                },
                _=>{}
            }
        }
        *self.stage.borrow_mut()=step;
        let screens:[&[u8];3]=[include_bytes!("start.jpg"),include_bytes!("next.jpg"),include_bytes!("complete.jpg")];
        frame.jpeg=screens[step].to_vec();
        Ok(frame)
    }
}

fn main() {
    let mut args: Vec<_> = std::env::args().skip(1).collect();
    assert_eq!(args.remove(0),"--stdin-text");
    let mut text = String::new();
    std::io::stdin().read_to_string(&mut text).unwrap();
    args.extend(["--text".into(),text]);
    let a=runner::parse_session(&args,true).unwrap();
    let (mut backends,handles)=fakes::backends(Some(FAKE_TARGET));
    let stage=Rc::new(RefCell::new(0));
    backends.capture=Box::new(ChangingCanvas{base:backends.capture,events:handles.posted.clone(),stage:stage.clone()});
    let result=runner::run_with_output("freefall-windows/fixture",&a,backends,RunHooks::fake(),|line|println!("{line}"));
    let clicks=handles.posted.borrow().iter().filter(|(_,event)|matches!(event,freefall_client_core::plan::PlannedEvent::MouseDown{..})).count();
    println!("Fake frames {} stage {} clicks {}",handles.grabs.borrow(),stage.borrow(),clicks);
    std::process::exit(runner::exit_code(result));
}
