/* AmigaDOS pager for one offline, exclusively used database. The main handle
 * owns the directory lock for its whole lifetime, including journal recovery.
 * Other SQLite ports do not participate in this lock. */
#include "sqlite3.h"
#include <proto/dos.h>
#include <string.h>
#include <stdio.h>
#include <limits.h>

#define GUARD "WeNe.lock"
typedef struct {
    sqlite3_file base;
    BPTR file, guard;
    int level;
    char temporary[64];
} Disk;
static int finish(sqlite3_file *p) {
    Disk *d=(Disk *)p;
    int ok=!d->file || Close(d->file);
    if (*d->temporary) DeleteFile(d->temporary);
    if (d->guard) {
        UnLock(d->guard);
        if (!DeleteFile(GUARD)) ok=0;
    }
    p->pMethods=NULL;
    return ok ? SQLITE_OK : SQLITE_IOERR_CLOSE;
}
/* AmigaDOS rejects seeks past EOF, including SQLite journal probes. */
static int position(Disk *d, sqlite3_int64 off, int n, int writing) {
    if (off<0 || off>LONG_MAX-n) return SQLITE_IOERR_SEEK;
    if (Seek(d->file,(LONG)off,OFFSET_BEGINNING)!=-1) return SQLITE_OK;
    if (Seek(d->file,0,OFFSET_END)==-1) return SQLITE_IOERR_SEEK;
    LONG end=Seek(d->file,0,OFFSET_CURRENT);
    if (end<0 || end>=off) return SQLITE_IOERR_SEEK;
    if (!writing) return SQLITE_IOERR_SHORT_READ;
    static const char zero[512]={0};
    while (end<off) {
        LONG part=off-end>512 ? 512 : (LONG)off-end;
        if (Write(d->file,(APTR)zero,part)!=part) return SQLITE_IOERR_WRITE;
        end+=part;
    }
    return SQLITE_OK;
}
static int fetch(sqlite3_file *p,void *buf,int n,sqlite3_int64 off) {
    Disk *d=(Disk *)p;
    int rc=position(d,off,n,0);
    if (rc==SQLITE_IOERR_SHORT_READ) memset(buf,0,n);
    if (rc) return rc;
    LONG got=Read(d->file,buf,n);
    if (got<0) return SQLITE_IOERR_READ;
    if (got==n) return SQLITE_OK;
    memset((char *)buf+got,0,n-got);
    return SQLITE_IOERR_SHORT_READ;
}
static int store(sqlite3_file *p,const void *buf,int n,sqlite3_int64 off) {
    Disk *d=(Disk *)p;
    int rc=position(d,off,n,1);
    if (rc) return rc;
    return Write(d->file,(APTR)buf,n)==n ? SQLITE_OK : SQLITE_IOERR_WRITE;
}
static int resize(sqlite3_file *p,sqlite3_int64 length) {
    BPTR f=((Disk *)p)->file;
    if (length<0 || length>LONG_MAX || Seek(f,0,OFFSET_BEGINNING)==-1 ||
        SetFileSize(f,(LONG)length,OFFSET_BEGINNING)!=length) return SQLITE_IOERR_TRUNCATE;
    return SQLITE_OK;
}
static int sync_file(sqlite3_file *p,int flags) {
    return Flush(((Disk *)p)->file) ? SQLITE_OK : SQLITE_IOERR_FSYNC;
}
static int file_size(sqlite3_file *p,sqlite3_int64 *size) {
    BPTR f=((Disk *)p)->file;
    if (Seek(f,0,OFFSET_END)==-1) return SQLITE_IOERR_FSTAT;
    LONG end=Seek(f,0,OFFSET_CURRENT);
    if (end<0) return SQLITE_IOERR_FSTAT;
    *size=end;
    return SQLITE_OK;
}
static int level(sqlite3_file *p,int value) {
    ((Disk *)p)->level=value;
    return SQLITE_OK;
}
static int reserved(sqlite3_file *p,int *out) {
    *out=((Disk *)p)->level>=SQLITE_LOCK_RESERVED;
    return SQLITE_OK;
}
static int control(sqlite3_file *p,int op,void *ptr) {return SQLITE_NOTFOUND;}
static int sector(sqlite3_file *p) {return 4096;}
static int caps(sqlite3_file *p) {return 0;}
static const sqlite3_io_methods methods={
    1,finish,fetch,store,resize,sync_file,file_size,level,level,reserved,control,sector,caps
};
static int access_file(sqlite3_vfs *v,const char *name,int mode,int *out) {
    BPTR lock=Lock(name,ACCESS_READ);
    *out=lock!=0;
    if (lock) UnLock(lock);
    else if (IoErr()!=ERROR_OBJECT_NOT_FOUND) return SQLITE_IOERR_ACCESS;
    return SQLITE_OK;
}
static int open_file(sqlite3_vfs *v,const char *name,sqlite3_file *p,int flags,int *out) {
    static unsigned serial;
    Disk *d=(Disk *)p;
    memset(d,0,sizeof *d);
    if (flags & SQLITE_OPEN_MAIN_DB) {
        if (!name || strcmp(name,"wekan.sqlite")) return SQLITE_CANTOPEN;
        d->guard=CreateDir(GUARD);
        if (!d->guard) return SQLITE_BUSY;
    }
    if (!name) {
        sqlite3_snprintf(sizeof d->temporary,d->temporary,"WeNe-sort-%08x",++serial);
        name=d->temporary;
    }
    int present=0;
    if (access_file(v,name,0,&present) || (present && (flags & SQLITE_OPEN_EXCLUSIVE)) ||
        (!present && !(flags & SQLITE_OPEN_CREATE))) {
        d->temporary[0]=0;
        finish(p);
        return SQLITE_CANTOPEN;
    }
    d->file=Open(name,present ? MODE_OLDFILE : MODE_NEWFILE);
    if (!d->file) {
        d->temporary[0]=0;
        finish(p);
        return SQLITE_CANTOPEN;
    }
    p->pMethods=&methods;
    if (out) *out=flags;
    return SQLITE_OK;
}
static int unlink_file(sqlite3_vfs *v,const char *name,int sync) {
    if (DeleteFile(name)) return SQLITE_OK;
    return IoErr()==ERROR_OBJECT_NOT_FOUND ? SQLITE_IOERR_DELETE_NOENT : SQLITE_IOERR_DELETE;
}
static int path(sqlite3_vfs *v,const char *name,int n,char *out) {
    if (strlen(name)>=(size_t)n) return SQLITE_CANTOPEN;
    strcpy(out,name);
    return SQLITE_OK;
}
static int randomness(sqlite3_vfs *v,int n,char *out) {
    struct DateStamp dt;
    DateStamp(&dt);
    unsigned seed=dt.ds_Tick+dt.ds_Minute*3000;
    for (int i=0;i<n;i++) {seed=1664525*seed+1013904223;out[i]=seed>>24;}
    return n;
}
static int no_sleep(sqlite3_vfs *v,int us) {return 0;}
static int clock_time(sqlite3_vfs *v,double *out) {
    struct DateStamp dt;
    DateStamp(&dt);
    *out=2443509.5+dt.ds_Days+(dt.ds_Minute+dt.ds_Tick/3000.0)/1440.0;
    return SQLITE_OK;
}
static sqlite3_vfs disk={
    .iVersion=1,.szOsFile=sizeof(Disk),.zName="AmigaDOS",.mxPathname=128,
    .xOpen=open_file,.xDelete=unlink_file,.xAccess=access_file,.xFullPathname=path,
    .xRandomness=randomness,.xSleep=no_sleep,.xCurrentTime=clock_time
};
int sqlite3_os_init(void){return sqlite3_vfs_register(&disk,1);}
int sqlite3_os_end(void){return SQLITE_OK;}
