(function () {
    var source = new File(__SOURCE__);
    if (!source.exists) { alert("Kadrift: исходный клип не найден"); return; }
    var catalog = [], i;
    for (i = 0; i < app.effects.length; i++) {
        var item = app.effects[i];
        if (item.displayName && item.matchName) {
            catalog.push({title:(item.category || "FX")+"   /   "+item.displayName, id:item.matchName});
        }
    }
    catalog.sort(function(a,b){return a.title>b.title?1:(a.title<b.title?-1:0);});
    var dlg=new Window("dialog","Kadrift 7.1   /   After Effects");
    dlg.orientation="column"; dlg.alignChildren="fill";
    dlg.add("statictext",undefined,"Выберите эффект или откройте композицию для ручной работы.");
    var search=dlg.add("edittext",undefined,"");
    var list=dlg.add("listbox",undefined,[],{multiselect:true});
    list.preferredSize=[580,310];
    function refresh(){
        var q=search.text.toLowerCase();list.removeAll();
        for(var j=0;j<catalog.length;j++){
            var fx=catalog[j];
            if((fx.title+" "+fx.id).toLowerCase().indexOf(q)>=0)list.add("item",fx.title).fxid=fx.id;
        }
    }
    search.onChanging=refresh; refresh();
    var preset=null, p=dlg.add("button",undefined,"Добавить пресет .ffx…");
    p.onClick=function(){preset=File.openDialog("Выберите пресет","*.ffx");if(preset)p.text=preset.name;};
    var buttons=dlg.add("group");buttons.alignment="right";
    buttons.add("button",undefined,"Отмена",{name:"cancel"});
    buttons.add("button",undefined,"Открыть композицию",{name:"ok"});
    if(dlg.show()!==1)return;
    app.beginUndoGroup("Kadrift 7.1");
    try{
        var project=app.project;
        var footage=project.importFile(new ImportOptions(source));
        var comp=project.items.addComp("Kadrift_"+source.parent.name,footage.width,footage.height,1,footage.duration,__FPS__);
        var layer=comp.layers.add(footage); layer.selected=true;
        comp.openInViewer();
        var ids=list.selection||[],failed=[];
        for(i=0;i<ids.length;i++){
            try{layer.property("ADBE Effect Parade").addProperty(ids[i].fxid);}catch(err){failed.push(ids[i].text);}
        }
        if(preset)layer.applyPreset(preset);
        if(failed.length)alert("Не удалось применить:\n"+failed.join("\n"));
        if(confirm("Добавить композицию в очередь рендера? Можно сначала настроить эффекты, затем нажать Render в AE. В Kadrift используйте «Из AE».")){
            var job=project.renderQueue.items.add(comp);
            var om=job.outputModule(1);
            var suffix=om.file?om.file.name.match(/\.[A-Za-z0-9]+$/):null;
            om.file=new File(source.parent.fsName+"/AE-result"+(suffix?suffix[0]:".avi"));
        }
    }catch(error){alert("Kadrift: "+error.toString());}
    finally{app.endUndoGroup();}
}());
