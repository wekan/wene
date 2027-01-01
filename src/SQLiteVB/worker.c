/* One bounded viewport per RunCommand. No database or board-sized buffers. */
#include "sqlite3.h"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <proto/dos.h>
#include <proto/exec.h>

#define DOC "_ferretdb_sjson"
#define F(key) "json_extract(" DOC ",'$." key "')"
#define TYPE(key) F("$s.p." key ".t")
#define LIVE "NOT coalesce(" F("archived") ",0) AND " F("deletedAt") " IS NULL"
#define ACTIVE F("boardId") "=?1 AND " LIVE
/* Offline snapshots have no authenticated actor. Apply normal editor locks
   even when moving in from outside the current viewport. */
#define JTYPE(key) "json_type(" DOC ",'$." key "')"
#define WRITABLE "coalesce(" JTYPE("roleExceptions") ",'object')='object' AND " \
    "coalesce(" JTYPE("roleExceptions.normal") ",'object')='object' AND " \
    "coalesce(" JTYPE("roleExceptions.normal.write") ",'true')='true'"
#define ORDER " ORDER BY " F("sort") "," F("_id")
#define CELL ACTIVE " AND " F("swimlaneId") "=?2 AND " F("listId") "=?3"
#define LIST 145
#define LANE 151
typedef struct {
    char title[64], id[48];
    unsigned char list,lane,rank,height;
    int skip;
    unsigned char unsupported,writable,padding[6];
} Item;
typedef struct {
    int top,left;
    unsigned char cols,rows,action,item,list,lane,rank,unused;
    int total,columns;
    char board[48],drag[48],padding[8];
} Window;
_Static_assert(sizeof(Item)==128 && sizeof(Window)==128,"VB layout");
typedef struct {Window w; Item data[159];} Page;
typedef struct {unsigned marker; Page viewport; unsigned char rows[33][128];} Exchange;
_Static_assert(sizeof(Exchange)==4+160*128+33*128,"VB exchange layout");
static Page page;
#define W page.w
#define ITEM(i) page.data[(i)-1]
static sqlite3 *db;
static char tables[4][128];

static void fail(const char *msg) {
    fprintf(stderr,"WeNe SQLite: %s (%s)\n",msg,db?sqlite3_errmsg(db):"input");
    if (db) {
        fprintf(stderr,"SQLite result %d\n",sqlite3_extended_errcode(db));
        sqlite3_stmt *s;
        while ((s=sqlite3_next_stmt(db,NULL))) sqlite3_finalize(s);
        if (!sqlite3_get_autocommit(db)) sqlite3_exec(db,"ROLLBACK",NULL,NULL,NULL);
        sqlite3_close(db);
    }
    exit(20);
}
static void sql(const char *text) {
    if (sqlite3_exec(db,text,NULL,NULL,NULL)) fail(text);
}
static sqlite3_stmt *query(int group,const char *pattern) {
    char *text=sqlite3_mprintf(pattern,tables[group]);
    sqlite3_stmt *s=NULL;
    if (!text || sqlite3_prepare_v2(db,text,-1,&s,NULL)) fail("prepare");
    sqlite3_free(text);
    return s;
}
static void bind(sqlite3_stmt *s,int i,const char *v) {
    if (sqlite3_bind_text(s,i,v,-1,SQLITE_TRANSIENT)) fail("bind");
}
static int next(sqlite3_stmt *s) {
    int rc=sqlite3_step(s);
    if (rc==SQLITE_ROW) return 1;
    if (rc!=SQLITE_DONE) fail("query");
    return 0;
}
static const char *text(sqlite3_stmt *s,int col,size_t size) {
    if (sqlite3_column_type(s,col)!=SQLITE_TEXT) fail("expected string");
    const char *p=(const char *)sqlite3_column_text(s,col);
    if (!p || !*p || strlen(p)>=size || strlen(p)!=(size_t)sqlite3_column_bytes(s,col))
        fail("empty or oversized field");
    return p;
}
static void discover(void) {
    const char *names[]={"boards","lists","swimlanes","cards"};
    for (int i=0;i<4;i++) {
        sqlite3_stmt *s=query(0,"SELECT table_name FROM _ferretdb_collections WHERE name=?");
        bind(s,1,names[i]);
        if (!next(s)) fail(names[i]);
        strcpy(tables[i],text(s,0,sizeof tables[i]));
        sqlite3_finalize(s);
    }
    sqlite3_stmt *s=query(0,"SELECT 1 FROM \"%w\" WHERE " F("_id") "=? AND " LIVE);
    bind(s,1,W.board);
    if (!next(s)) fail("unknown board");
    sqlite3_finalize(s);
}
static void read_title(sqlite3_stmt *s,int col,Item *r) {
    const char *title=(const char *)sqlite3_column_text(s,col);
    int size=sqlite3_column_bytes(s,col);
    if (title && size>0 && size<64 && strlen(title)==(size_t)size)
        strcpy(r->title,title);
}
static void read_item(sqlite3_stmt *s,Item *r) {
    strcpy(r->id,text(s,0,sizeof r->id));
    read_title(s,1,r);
}
static int clamp(int offset,int total,int visible) {
    if (total<=visible || offset<0) return 0;
    return offset>total-visible ? total-visible : offset;
}
static void load_page(void) {
    memset(page.data,0,sizeof page.data);
    sqlite3_stmt *s=query(1,"SELECT count(*) FROM \"%w\" WHERE " ACTIVE);
    bind(s,1,W.board);
    if (!next(s) || (W.columns=sqlite3_column_int(s,0))<=0) fail("no lists");
    sqlite3_finalize(s);
    W.left=clamp(W.left,W.columns,W.cols);
    s=query(1,"SELECT " F("_id") "," F("title") "," WRITABLE " FROM \"%w\" WHERE " ACTIVE ORDER " LIMIT ?2 OFFSET ?3");
    bind(s,1,W.board);
    sqlite3_bind_int(s,2,W.cols);
    sqlite3_bind_int(s,3,W.left);
    int end=LIST;
    while (next(s)) {
        Item *list=&ITEM(end++);
        read_item(s,list);
        list->writable=sqlite3_column_int(s,2)==1;
    }
    sqlite3_finalize(s);

    /* Count heights without fetching card bodies or offscreen titles. */
    sqlite3_stmt *lanes=query(2,"SELECT " F("_id") " FROM \"%w\" WHERE " ACTIVE ORDER);
    sqlite3_stmt *height=query(3,"SELECT max(n) FROM (SELECT count(*) AS n FROM \"%w\" WHERE "
        ACTIVE " AND " F("swimlaneId") "=?2 GROUP BY " F("listId") ")");
    bind(height,1,W.board);
    bind(lanes,1,W.board);
    int lane=LANE;
    W.total=0;
    while (next(lanes)) {
        const char *id=text(lanes,0,48);
        bind(height,2,id);
        if (!next(height)) fail("lane count");
        int lines=sqlite3_column_int(height,0);
        sqlite3_reset(height);
        if (lines<3) lines=3;
        if (lines>1000000-W.total) fail("board exceeds scroll range");
        int start=W.total;
        W.total+=lines;
        if (W.total<=W.top || start>=W.top+W.rows) continue;
        if (lane>159) fail("viewport");
        Item *r=&ITEM(lane++);
        strcpy(r->id,id);
        r->skip=start<W.top ? W.top-start : 0;
        int available=W.top+W.rows-start;
        r->height=(lines<available ? lines : available)-r->skip;
    }
    sqlite3_finalize(height);
    sqlite3_finalize(lanes);
    if (!W.total) fail("no swimlanes");
    int top=clamp(W.top,W.total,W.rows);
    if (top!=W.top) {
        W.top=top;
        load_page();
        return;
    }
    int card=1;
    for (int l=LANE;l<lane;l++) {
        Item *r=&ITEM(l);
        s=query(2,"SELECT " F("title") " FROM \"%w\" WHERE " ACTIVE " AND " F("_id") "=?2");
        bind(s,1,W.board);bind(s,2,r->id);
        if (!next(s)) fail("lane title");
        read_title(s,0,r);
        sqlite3_finalize(s);
        for (int c=LIST;c<end;c++) {
            s=query(3,"SELECT " F("_id") "," F("title") " FROM \"%w\" WHERE " CELL ORDER " LIMIT ?4 OFFSET ?5");
            bind(s,1,W.board);bind(s,2,r->id);bind(s,3,ITEM(c).id);
            sqlite3_bind_int(s,4,r->height);
            sqlite3_bind_int(s,5,r->skip);
            int rank=0;
            while (next(s)) {
                if (card>=LIST) fail("viewport capacity");
                Item *a=&ITEM(card++);
                read_item(s,a);
                a->list=c; a->lane=l; a->rank=rank++;
            }
            sqlite3_finalize(s);
        }
    }
}
static const char *identity(int n) {
    if (n<1 || n>159 || !ITEM(n).id[0] || !memchr(ITEM(n).id,0,48)) fail("invalid ID");
    return ITEM(n).id;
}
/* Re-read the authoritative documents under BEGIN IMMEDIATE. Neither the
   saved drag identity nor the editor's page flags authorize a write. */
static void require_list(const char *id) {
    sqlite3_stmt *s=query(1,"SELECT " WRITABLE " FROM \"%w\" WHERE " ACTIVE " AND " F("_id") "=?2");
    bind(s,1,W.board);bind(s,2,id);
    if (!next(s) || sqlite3_column_int(s,0)!=1 || next(s)) fail("list write denied");
    sqlite3_finalize(s);
}
static void require_card(const char *id) {
    sqlite3_stmt *s=query(3,"SELECT " F("listId") " FROM \"%w\" WHERE " ACTIVE
        " AND " F("_id") "=?2 AND " TYPE("listId") "='string'");
    bind(s,1,W.board);bind(s,2,id);
    if (!next(s)) fail("unknown card");
    require_list(text(s,0,48));
    if (next(s)) fail("ambiguous card");
    sqlite3_finalize(s);
}
static void change(void) {
    sqlite3_stmt *s=query(0,"SELECT 1 FROM sqlite_schema WHERE type='trigger' LIMIT 1");
    if (next(s)) fail("unsupported triggers");
    sqlite3_finalize(s);
    int i=W.item;
    const char *id=W.action==1 ? identity(i) : W.drag;
    if (!id[0] || !memchr(id,0,48)) fail("drag identity");
    if (W.action==1) {
        if (i<LIST) require_card(id);
        else if (i<LANE) require_list(id);
        if (!ITEM(i).title[0] || !memchr(ITEM(i).title,0,64)) fail("title");
        s=query(i<LIST?3:i<LANE?1:2,"UPDATE \"%w\" SET " DOC "=CASE typeof(" DOC ") WHEN 'blob' THEN "
            "jsonb_set(" DOC ",'$.title',?3) ELSE json_set(" DOC ",'$.title',?3) END WHERE "
            ACTIVE " AND " F("_id") "=?2 AND " TYPE("title") "='string'");
        bind(s,3,ITEM(i).title);
    } else {
        if (W.action!=2 || W.list<LIST || W.list>=LANE || W.lane<LANE ||
            W.lane>159 || W.rank>=24) fail("move");
        const char *list=identity(W.list),*lane=identity(W.lane);
        require_card(id);
        require_list(list);
        s=query(2,"SELECT 1 FROM \"%w\" WHERE " ACTIVE " AND " F("_id") "=?2");
        bind(s,1,W.board);bind(s,2,lane);
        if (!next(s) || next(s)) fail("invalid destination lane");
        sqlite3_finalize(s);
        int rank=ITEM(W.lane).skip+W.rank;
        if (rank<0 || rank>1000000) fail("rank");
        /* Only the adjacent sort values are needed for a move. */
        s=query(3,"SELECT " F("sort") " FROM \"%w\" WHERE " CELL " AND " F("_id") "<>?4" ORDER " LIMIT 2 OFFSET ?5");
        bind(s,1,W.board);bind(s,2,lane);bind(s,3,list);bind(s,4,id);
        sqlite3_bind_int(s,5,rank?rank-1:0);
        double value=0;
        if (next(s)) {
            double a=sqlite3_column_double(s,0);
            if (!rank) value=a-1;
            else if (!next(s)) value=a+1;
            else {
                double b=sqlite3_column_double(s,0);
                value=a+(b-a)/2;
                if (!(value>a && value<b)) fail("no sort gap");
            }
        } else if (rank) {
            /* The target cell may end above a vertically scrolled viewport. */
            sqlite3_finalize(s);
            s=query(3,"SELECT max(" F("sort") ") FROM \"%w\" WHERE " CELL " AND " F("_id") "<>?4");
            bind(s,1,W.board);bind(s,2,lane);bind(s,3,list);bind(s,4,id);
            if (next(s) && sqlite3_column_type(s,0)!=SQLITE_NULL) value=sqlite3_column_double(s,0)+1;
        }
        sqlite3_finalize(s);
#define ARGS ",'$.listId',?3,'$.swimlaneId',?4,'$.sort',?5)"
        s=query(3,"UPDATE \"%w\" SET " DOC "=CASE typeof(" DOC ") WHEN 'blob' THEN jsonb_set(" DOC ARGS
            " ELSE json_set(" DOC ARGS " END WHERE " ACTIVE " AND " F("_id") "=?2 AND "
            TYPE("listId") "='string' AND " TYPE("swimlaneId") "='string' AND " F("$s.p.sort.bits")
            " IS NULL AND (" TYPE("sort") "='double' OR (" TYPE("sort") " IN ('int','long') AND typeof(?5)='integer'))");
        bind(s,3,list);bind(s,4,lane);
        if (value>=-2147483647 && value<=2147483647 && value==(int)value) sqlite3_bind_int(s,5,(int)value);
        else sqlite3_bind_double(s,5,value);
    }
    bind(s,1,W.board);bind(s,2,id);
    if (next(s) || sqlite3_changes(db)!=1) fail("card or title update");
    sqlite3_finalize(s);
}
#include "details.inc"

/* Reuse the detail buffer for one fixed-size year. Keep the viewport intact.
   UTC matches the date fields in details.inc. */
static void calendar(Exchange *exchange) {
    unsigned year=((unsigned char)W.padding[0]<<8)|(unsigned char)W.padding[1];
    if (!year || year>9999) fail("calendar year");
    unsigned short counts[12][31]={{0}};
    char *sql_text=sqlite3_mprintf(
        "SELECT strftime('%%Y%%m%%d',CASE WHEN typeof(" F("dueAt") ") IN ('integer','real')"
        " THEN datetime(" F("dueAt") "/1000.0,'unixepoch') ELSE " F("dueAt") " END)"
        " FROM \"%w\" WHERE " ACTIVE " AND " F("dueAt") " IS NOT NULL"
        " AND " F("listId") " IN (SELECT " F("_id") " FROM \"%w\" WHERE " ACTIVE ")"
        " AND " F("swimlaneId") " IN (SELECT " F("_id") " FROM \"%w\" WHERE " ACTIVE ")",
        tables[3],tables[1],tables[2]);
    sqlite3_stmt *s=NULL;
    if (!sql_text || sqlite3_prepare_v2(db,sql_text,-1,&s,NULL)) fail("calendar");
    sqlite3_free(sql_text);
    bind(s,1,W.board);
    while (next(s)) {
        int date=sqlite3_column_int(s,0),m=date/100%100,d=date%100;
        if (date/10000==year && m>=1 && m<=12 && d>=1 && d<=31 && counts[m-1][d-1]<9999)
            counts[m-1][d-1]++;
    }
    sqlite3_finalize(s);
    memcpy(exchange->rows,counts,sizeof counts);
}

int main(int argc,char **argv) {
    Exchange *exchange=FindTask(NULL)->tc_UserData;
    if (argc!=2 || strcmp(argv[1],"page") || !exchange || exchange->marker!=0x574e4531) {
        puts("Start KanbanVB.hunk to edit the SQLite board.");
        return 20;
    }
    page=exchange->viewport;
    if (!W.cols || W.cols>6 || !W.rows || W.rows>24 || W.top<0 || W.top>1000000) fail("viewport");
    FILE *f=fopen("Board.id","rb");
    char id[52];
    if (!f || !fgets(id,sizeof id,f) || fgetc(f)!=EOF || fclose(f)) fail("Board.id");
    id[strcspn(id,"\r\n")]=0;
    if (!*id || strlen(id)>=48 || (W.board[0] && strncmp(W.board,id,sizeof W.board))) fail("board ID");
    strcpy(W.board,id);
    f=fopen("wekan.sqlite","rb");
    unsigned char header[20];
    if (!f || fread(header,1,20,f)!=20 || fclose(f) || header[18]!=1 || header[19]!=1)
        fail("use an offline DELETE-mode database");
    BPTR wal=Lock("wekan.sqlite-wal",ACCESS_READ);
    if (wal) {UnLock(wal);fail("WAL file present");}
    sqlite3_hard_heap_limit64(2*1024*1024);
    if (sqlite3_open_v2("wekan.sqlite",&db,SQLITE_OPEN_READWRITE,NULL)) fail("open database");
    sqlite3_db_config(db,SQLITE_DBCONFIG_DEFENSIVE,1,NULL);
    sqlite3_db_config(db,SQLITE_DBCONFIG_TRUSTED_SCHEMA,0,NULL);
    sql("PRAGMA cache_size=-256; PRAGMA temp_store=FILE; PRAGMA synchronous=FULL;");
    sql(W.action==1 || W.action==2?"BEGIN IMMEDIATE":"BEGIN");
    discover();
    if (W.action==4) calendar(exchange);
    else if (W.action==3) details();
    else {
        if (W.action) change();
        load_page();
        W.action=0;
    }
    sql("COMMIT");
    if (sqlite3_close(db)) fail("close");
    if (W.action==3) memcpy(exchange->rows,lines,sizeof lines);
    else if (W.action!=4) exchange->viewport=page;
    exchange->marker=0x574e4f4b;
    return 0;
}
