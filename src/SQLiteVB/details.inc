/* Included by worker.c. One selected document and one page of display lines. */
typedef struct {
    const char *section,*heading,*key,*anchor,*flag,*label,*path;
    int enabled;
} Field;
static const Field fields[]={
#include "fields.inc"
};
enum { NF=sizeof fields/sizeof fields[0] };
static unsigned char lines[33][128];
static int skip,limit,width,count;
static const char *card_id;
static int full(void) {return count>limit;}
static void line(int heading,const char *label,const char *value) {
    unsigned char buf[124];
    int n=0;
    if (label && *label) {
        while (*label && n<width-3) buf[n++]=*label++;
        buf[n++]=':';buf[n++]=' ';
    }
    const unsigned char *p=(const unsigned char *)(value && *value?value:"-");
    while (!full()) {
        if (n==width || !*p || *p=='\n') {
            if (skip) skip--;
            else if (++count<=limit) {
                lines[count][0]=heading;
                lines[count][1]=n;
                memcpy(lines[count]+2,buf,n);
            }
            if (!*p) break;
            if (*p=='\n') p++;
            n=0;
            continue;
        }
        unsigned ch=*p++;
        if (ch>=128) {
            if ((ch==194 || ch==195) && (*p&192)==128) ch=(ch-194)*64+*p++;
            else {
                ch='?';
                while ((*p&192)==128) p++;
            }
        }
        buf[n++]=ch<32 || (ch>=127 && ch<160)?' ':ch;
    }
}
static const char *strcol(sqlite3_stmt *s,int i) {
    return (const char *)sqlite3_column_text(s,i);
}
static sqlite3_stmt *related(const char *collection,const char *pattern,const char *key) {
    sqlite3_stmt *meta=query(0,"SELECT table_name FROM _ferretdb_collections WHERE name=?");
    bind(meta,1,collection);
    sqlite3_stmt *s=NULL;
    if (next(meta)) {
        char *sqltext=sqlite3_mprintf(pattern,text(meta,0,128));
        if (!sqltext || sqlite3_prepare_v2(db,sqltext,-1,&s,NULL)) fail("related records");
        sqlite3_free(sqltext);
        bind(s,1,key);
        if (sqlite3_bind_parameter_count(s)>1) bind(s,2,W.board);
    }
    sqlite3_finalize(meta);
    return s;
}
#define SAME_BOARD " AND coalesce(" F("boardId") ",?2)=?2 AND " F("deletedAt") " IS NULL"
static void children(const char *name) {
    const char *pattern;
    if (!strcmp(name,"cards"))
        pattern="SELECT " F("title") " FROM \"%w\" WHERE " F("parentId") "=?1" SAME_BOARD
            " AND NOT coalesce(" F("archived") ",0) ORDER BY " F("subtaskSort");
    else if (!strcmp(name,"checklists"))
        pattern="SELECT " F("title") "," F("_id") " FROM \"%w\" WHERE " F("cardId") "=?1" SAME_BOARD ORDER;
    else if (!strcmp(name,"attachments"))
        pattern="SELECT coalesce(" F("name") "," F("fileName") ") FROM \"%w\" WHERE coalesce("
            F("cardId") "," F("meta.cardId") ")=?1" SAME_BOARD;
    else if (!strcmp(name,"activities"))
        pattern="SELECT " F("activityType") " FROM \"%w\" WHERE " F("cardId") "=?1" SAME_BOARD " ORDER BY " F("createdAt") " DESC";
    else
        pattern="SELECT " F("text") " FROM \"%w\" WHERE " F("cardId") "=?1" SAME_BOARD " ORDER BY " F("createdAt") " DESC";
    sqlite3_stmt *s=related(name,pattern,card_id);
    int seen=0;
    while (s && !full() && next(s)) {
        seen++;
        line(0,NULL,strcol(s,0));
        if (!strcmp(name,"checklists") && strcol(s,1)) {
            sqlite3_stmt *items=related("checklistItems","SELECT CASE WHEN " F("isFinished")
                " THEN '[x] ' ELSE '[ ] ' END || " F("title") " FROM \"%w\" WHERE " F("checklistId") "=?1" SAME_BOARD ORDER,strcol(s,1));
            while (items && !full() && next(items)) line(0,NULL,strcol(items,0));
            sqlite3_finalize(items);
        }
    }
    sqlite3_finalize(s);
    if (!seen) line(0,NULL,"-");
}
static int setting(sqlite3_stmt *s,const char *key,int fallback) {
    sqlite3_reset(s);
    bind(s,1,key);
    if (!next(s) || sqlite3_column_type(s,0)==SQLITE_NULL) return fallback;
    return sqlite3_column_int(s,0);
}
static const char *lookup(sqlite3_stmt *value,const char *path) {
    sqlite3_reset(value);
    bind(value,1,path);
    if (!next(value)) fail("selected card");
    return strcol(value,0);
}
static void header(sqlite3_stmt *value,const char *path,const char *label) {
    const char *v=lookup(value,path);
    if (!v || !*v || !strcmp(v,"{}") || !strcmp(v,"[]")) return;
    sqlite3_stmt *ref=NULL;
    if (!strcmp(path,"parentId") || !strcmp(path,"linkedId"))
        ref=related("cards","SELECT " F("title") " FROM \"%w\" WHERE " F("_id") "=?1 AND NOT coalesce(" F("archived") ",0)",v);
    line(0,label,ref && next(ref)?strcol(ref,0):v);
    sqlite3_finalize(ref);
}
static void render_value(const Field *f,sqlite3_stmt *value) {
    if (*f->path=='@') {
        if (!strcmp(f->key,"textNotes")) line(1,NULL,f->label);
        children(f->path+1);
        return;
    }
    const char *label=strcmp(f->heading,f->label)?f->label:NULL;
    const char *v=lookup(value,f->path);
    if (!v || !strcmp(v,"[]")) {
        if (!strcmp(f->key,"requestedBy")) v=lookup(value,"requesters");
        if (!strcmp(f->key,"assignedBy")) v=lookup(value,"assigners");
        if (!strcmp(f->key,"location")) {
            v=lookup(value,"locationName");
            if (!v) v=lookup(value,"locationAddress");
        }
    }
    if (v && (!strcmp(f->key,"showLists") || !strcmp(f->key,"swimlaneName"))) {
        int list=!strcmp(f->key,"showLists");
        for (int i=list?LIST:LANE;i<(list?LANE:160);i++)
            if (!strcmp(v,ITEM(i).id)) {v=ITEM(i).title;break;}
    }
    if (v && !strcmp(f->key,"creator")) {
        sqlite3_stmt *user=related("users","SELECT coalesce(" F("profile.fullname") "," F("username") ") FROM \"%w\" WHERE " F("_id") "=?1",v);
        line(0,label,user && next(user)?strcol(user,0):v);
        sqlite3_finalize(user);
    } else if (v && *v=='[' && (!strcmp(f->key,"labels") || !strcmp(f->key,"members") ||
        !strcmp(f->section,"members") || !strcmp(f->key,"customFields"))) {
        sqlite3_stmt *items=query(0,"SELECT value,type FROM json_each(?1)");
        bind(items,1,v);
        int any=0;
        while (!full() && next(items)) {
            const char *id=strcol(items,0);
            sqlite3_stmt *name=NULL;
            if (id && !strcmp(f->key,"labels"))
                name=related("boards","SELECT json_extract(j.value,'$.name') FROM \"%w\",json_each(" DOC ",'$.labels') j WHERE json_extract(j.value,'$._id')=?1 AND " F("_id") "=?2",id);
            if (id && !strcmp(f->section,"members"))
                name=related("users","SELECT coalesce(" F("profile.fullname") "," F("username") ") FROM \"%w\" WHERE " F("_id") "=?1",id);
            if (id && !strcmp(f->key,"customFields") && !strcmp(strcol(items,1),"object"))
                name=related("customFields","SELECT " F("name") "||': '||coalesce(json_extract(?1,'$.value'),'-') FROM \"%w\" WHERE " F("_id") "=json_extract(?1,'$._id')",id);
            line(0,any?NULL:label,name && next(name)?strcol(name,0):id);
            sqlite3_finalize(name);
            any++;
        }
        sqlite3_finalize(items);
        if (!any) line(0,label,NULL);
    } else line(0,label,v);
}
static void details(void) {
    card_id=identity(W.item);
    limit=(unsigned char)W.padding[0];
    width=(unsigned char)W.padding[1];
    skip=(unsigned char)W.padding[2]*limit;
    if (W.item>=LIST || limit<1 || limit>32 || width<20 || width>120) fail("details range");
    sqlite3_stmt *flags=query(0,"SELECT json_extract(" DOC ",'$.'||?1) FROM \"%w\" WHERE " F("_id") "=?2 AND NOT coalesce(" F("archived") ",0)");
    bind(flags,2,W.board);
    sqlite3_stmt *order=query(0,"SELECT j.value FROM \"%w\",json_each(" DOC ",?1) j WHERE " F("_id") "=?2 ORDER BY j.key");
    bind(order,2,W.board);
    int section[NF],rank[NF],hidden[NF],sequence[NF];
    int group=0;
    for (int i=0;i<NF;i++) {
        if (i && strcmp(fields[i-1].section,fields[i].section)) group++;
        section[i]=1000+group;rank[i]=1000+i;hidden[i]=0;sequence[i]=i;
    }
    const char *paths[]={"$.cardSettingsSectionOrder","$.cardFieldOrder","$.cardSettingsHiddenOnCard"};
    for (int k=0;k<3;k++) {
        sqlite3_reset(order);
        bind(order,1,paths[k]);
        int pos=0;
        while (next(order) && pos<1000) {
            const char *v=strcol(order,0);
            if (!v) continue;
            for (int i=0;i<NF;i++) {
                if (k==0 && section[i]>=1000 && !strcmp(fields[i].section,v)) section[i]=pos;
                if (k==1 && rank[i]>=1000) {
                    const char *group=fields[i].section;
                    if (!strcmp(fields[i].anchor,v) ||
                        (!strcmp(v,"dates") && !strcmp(group,"date")) ||
                        (!strcmp(v,"sort") && (!strcmp(group,"card") || !strcmp(group,"time"))) ||
                        (!strcmp(v,"voteAndPoker") && (!strcmp(group,"vote") || !strcmp(group,"poker"))))
                        rank[i]=pos;
                }
                if (k==2 && !strcmp(fields[i].section,v)) hidden[i]=1;
            }
            pos++;
        }
    }
    sqlite3_finalize(order);
    for (int i=1;i<NF;i++) {
        int j=i;
        while (j>0) {
            int a=sequence[j-1];
            if (section[a]<section[i] || (section[a]==section[i] && rank[a]<=rank[i])) break;
            sequence[j]=a;
            j--;
        }
        sequence[j]=i;
    }
    /* Hold the selected record only while rendering this page. Bind the
     * SQLite value once so looking up another field cannot scan cards again. */
    sqlite3_stmt *card=query(3,"SELECT " DOC " FROM \"%w\" WHERE " ACTIVE " AND " F("_id") "=?2");
    bind(card,1,W.board);bind(card,2,card_id);
    if (!next(card)) fail("selected card");
    sqlite3_stmt *value=query(0,"SELECT CASE WHEN ?1 IN ('receivedAt','startAt','dueAt','endAt','flowStartAt','reminderAt') "
        "AND typeof(json_extract(?2,'$.'||?1)) IN ('integer','real') THEN "
        "strftime('%%Y-%%m-%%d %%H:%%M UTC',json_extract(?2,'$.'||?1)/1000,'unixepoch') "
        "ELSE json_extract(?2,'$.'||?1) END");
    if (sqlite3_bind_value(value,2,sqlite3_column_value(card,0))) fail("card fields");
    sqlite3_finalize(card);
    if (setting(flags,"allowsCardNumber",0)) header(value,"cardNumber","Card number");
    if (ITEM(W.item).padding[0]) header(value,"title",NULL);
    if (setting(flags,"allowsParentCardOnCard",1)) {
        header(value,"parentId","Parent card");
        header(value,"parentIds","Also a subtask of");
    }
    if (setting(flags,"allowsLinkedCardOnCard",1)) header(value,"linkedId","Linked card");
    if (setting(flags,"allowsCoverAttachmentOnCard",1)) header(value,"coverId","Cover");
    header(value,"assigneeEffort","Effort");
    int previous=-1,comments=1;
    for (int k=0;k<NF && !full();k++) {
        int i=sequence[k];
        const Field *f=&fields[i];
        if (hidden[i] && !strcmp(f->section,"comments")) comments=0;
        if (hidden[i]) continue;
        if (!strcmp(f->section,"description")) {
            if (setting(flags,"allowsDescriptionTitle",1)) line(1,NULL,f->heading);
            if (setting(flags,f->flag,f->enabled)) render_value(f,value);
            continue;
        }
        if (!setting(flags,f->flag,f->enabled)) continue;
        if (!strcmp(f->key,"atRisk") || !strcmp(f->key,"forecast") || !strcmp(f->key,"reminderAt")) {
            sqlite3_reset(value);bind(value,1,f->path);
            if (!next(value) || !strcol(value,0)) continue;
        }
        if (previous!=section[i])
            line(1,NULL,f->heading);
        previous=section[i];
        render_value(f,value);
        if (!strcmp(f->key,"dueDate")) {
            header(value,"dueComplete","Completed");
            header(value,"reminderAt","Reminder");
        }
    }
    if (!full() && comments && setting(flags,"allowsActivities",1)) {
        line(1,NULL,"Activities");
        children("activities");
    }
    sqlite3_finalize(flags);sqlite3_finalize(value);
    lines[0][0]=full()?limit:count;
    lines[0][1]=full();
    if (!SetVar("WeNeLines",(STRPTR)lines,sizeof lines,LOCAL_BYTES)) fail("card lines");
}
