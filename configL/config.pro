! Pro/ENGINEER 2001 Default Config & Shortcuts (configL) | By LHL | https://github.com/lhl1/PROE2001_L_Win11
menu_translation both
template_designasm $PRO_DIRECTORY\templates\mmns_asm_design.asm
template_solidpart $PRO_DIRECTORY\templates\mmns_part_solid.prt
sketcher_starts_in_2d no
spin_with_part_entities yes
flip_arrow_scale 2
save_model_display shading_med
mapkey ` ~ Activate `main_dlg_cur` `ProCmdViewSketchView.sket`;
mapkey 1 ~ Select `main_dlg_cur` `ProCmdEnvMdlDisp.mdisp`1  `Wireframe`;
mapkey 2 ~ Select `main_dlg_cur` `ProCmdEnvMdlDisp.mdisp`1  `Shading`;
mapkey $F4 ~ Activate `main_dlg_cur` `ProCmdEnvDtmDisp.ddisp`0;
mapkey $F6 ~ Select `main_dlg_cur` `MenuBar1`1  `Analysis`;\
mapkey(continued) ~ Close `main_dlg_cur` `MenuBar1`;\
mapkey(continued) ~ Activate `main_dlg_cur` `Analysis.psh_analysis_measure`;\
mapkey(continued) ~ Open `measure` `MsrTypeOptions`;~ Close `measure` `MsrTypeOptions`;\
mapkey(continued) ~ Select `measure` `MsrTypeOptions`1  `Distance`;
mapkey $F8 ~ Select `main_dlg_cur` `MenuBar1`1  `Analysis`;\
mapkey(continued) ~ Close `main_dlg_cur` `MenuBar1`;\
mapkey(continued) ~ Activate `main_dlg_cur` `Analysis.psh_analysis_surfanl`;\
mapkey(continued) ~ FocusIn `srfanal` `GaussSelSrf_btn`;~ FocusIn `srfanal` `GaussSelSrf_btn`;\
mapkey(continued) ~ Open `srfanal` `TypeOptionMenu`;~ FocusIn `srfanal` `TypeOptionMenu`;\
mapkey(continued) ~ Close `srfanal` `TypeOptionMenu`;\
mapkey(continued) ~ Select `srfanal` `TypeOptionMenu`1  `DraftCheck`;\
mapkey(continued) ~ Open `srfanal` `DraftSelSrf_menu`;~ FocusIn `srfanal` `DraftSelSrf_menu`;\
mapkey(continued) ~ Close `srfanal` `DraftSelSrf_menu`;\
mapkey(continued) ~ Select `srfanal` `DraftSelSrf_menu`1  `PART`;\
mapkey(continued) ~ Select `srfanal` `DraftOpt_rad`1  `2`;\
mapkey(continued) ~ Update `srfanal` `DraftAngle_pan` `0.250000`;
mapkey $F5 #FEATURE;#CREATE;
mapkey $F7 ~ Select `main_dlg_cur` `MenuBar1`1  `Analysis`;\
mapkey(continued) ~ Close `main_dlg_cur` `MenuBar1`;\
mapkey(continued) ~ Activate `main_dlg_cur` `Analysis.psh_analysis_modelanl`;\
mapkey(continued) ~ Open `modelprop` `MPTypeOptions`;~ Close `modelprop` `MPTypeOptions`;\
mapkey(continued) ~ Select `modelprop` `MPTypeOptions`1  `GlobalInterference`;\
mapkey(continued) ~ Resize `modelprop` `modelprop`4 26.576271 0.000000 10.513690 16.683181;
mapkey q ~ Select `main_dlg_cur` `MenuBar1`1  `File`;\
mapkey(continued) ~ Close `main_dlg_cur` `MenuBar1`;\
mapkey(continued) ~ Activate `main_dlg_cur` `File.psh_rename`;
mapkey 3 ~ Select `main_dlg_cur` `MenuBar1`1  `View`;\
mapkey(continued) ~ Close `main_dlg_cur` `MenuBar1`;\
mapkey(continued) ~ Select `main_dlg_cur` `View.cb_view_mdlsetup`;\
mapkey(continued) ~ Close `main_dlg_cur` `View.cb_view_mdlsetup`;\
mapkey(continued) ~ Activate `main_dlg_cur` `psh_view_appearances`;
mapkey z ~ Select `main_dlg_cur` `MenuBar1`1  `View`;\
mapkey(continued) ~ Close `main_dlg_cur` `MenuBar1`;\
mapkey(continued) ~ Activate `main_dlg_cur` `View.psh_view_lyrs`;
mapkey a #CREATE;#TWEAK;#REPLACE;
mapkey w #FEATURE;#CREATE;#SURFACE;#NEW;#COPY;#DONE;
mapkey s #CREATE;#SURFACE;#NEW;#ADVANCED;#DONE;#BOUNDARIES;#DONE;#DONE;\
mapkey(continued) #CHAIN;
mapkey f #FEATURE;#CREATE;#SURFACE;#MERGE;\
mapkey(continued) ~ FocusIn `Odui_Dlg_00` `sel.selbut.parent_quilt#0`;
mapkey d #CREATE;#PROTRUSION;#USE QUILT;#DONE;\
mapkey(continued) ~ FocusIn `Odui_Dlg_00` `sel.selbut.quilt#0`;
mapkey r #CREATE;#ROUND;
mapkey g #FEATURE;#CREATE;#TWEAK;#DRAFT;
mapkey t #FEATURE;#CREATE;#CHAMFER;#EDGE;
mapkey c #QUIT;#CREATE;#SURFACE;#NEW;
mapkey $F1 ~ Select `main_dlg_cur` `MenuBar1`1  `Sketch`;\
mapkey(continued) ~ Close `main_dlg_cur` `MenuBar1`;\
mapkey(continued) ~ Activate `main_dlg_cur` `Sketch.pshReferences`;
mapkey q #CREATE;#CUT;
mapkey e #CREATE;#PROTRUSION;
mapkey 1 #CREATE;#SURFACE;#NEW;#OFFSET;#DONE;\
mapkey(continued) ~ FocusIn `Odui_Dlg_00` `sel.selbut.surface#0`;
mapkey v #FEATURE;#CREATE;#SURFACE;#TRANSFORM;
mapkey b #CREATE;#SURFACE;#TRIM;
mapkey h #CREATE;#SURFACE;#NEW;#ADVANCED;#DONE;#FREE FORM;#DONE;
mapkey y #FEATURE;#CREATE;#SURFACE;#SURFACE;#EXTEND;
mapkey k ~ Activate `main_dlg_cur` `ProCmdSketConstrain.sket_r`1 ;\
mapkey(continued) ~ Activate `sk_amp` `SymmetryPhB`;
mapkey l ~ Activate `main_dlg_cur` `tbLines` `ProCmdSketCenterline.tbLine`;\
mapkey(continued) ~ Activate `main_dlg_cur` `ProCmdSketCenterline.tbLine`1;
mapkey u #FEATURE;#CREATE;#TWEAK;#OFFSET;#WHOLE SURF;#DONE;
mapkey i ~ Activate `main_dlg_cur` `ProCmdDatumCurve.datum`;#COMPOSITE;#DONE;\
mapkey(continued) #APPROXIMATE;#DONE;
mapkey 2 @MAPKEY_LABEL3;#DONE;%3;~ Open `appearance_mgr` `OSelectType`;\
mapkey(continued) ~ Close `appearance_mgr` `OSelectType`;\
mapkey(continued) ~ Select `appearance_mgr` `OSelectType`1  `Surfaces`;#SOLID SURFS;\
mapkey(continued) @PAUSE_FOR_SCREEN_PICK;@PAUSE_FOR_SCREEN_PICK;#DONE;
step_appearance_layers_groups yes
max_animation_time 0
pro_colormap_path $PRO_DIRECTORY\configL
mdl_tree_cfg_file $PRO_DIRECTORY\configL\tree.cfg
