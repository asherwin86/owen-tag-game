package com.owen.taggame;

import android.app.Activity;
import android.content.ContentProvider;
import android.content.ContentValues;
import android.content.Intent;
import android.database.Cursor;
import android.database.MatrixCursor;
import android.net.Uri;
import android.os.Build;
import android.os.ParcelFileDescriptor;
import android.provider.OpenableColumns;
import android.provider.Settings;
import java.io.File;
import java.io.FileNotFoundException;

/**
 * Tag Game auto updates on Android / Android TV / Meta Quest: hands a downloaded APK to Android's installer.
 * Returns "" when the installer opened, "ALLOW" when you first need to let Tag Game install updates, or an error.
 */
public class TagUpdater {
    public static String install(Activity a, String path) {
        try {
            File f = new File(path);
            if (!f.exists()) return "the downloaded file is missing";
            if (Build.VERSION.SDK_INT >= 26 && !a.getPackageManager().canRequestPackageInstalls()) {
                Intent s = new Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES, Uri.parse("package:" + a.getPackageName()));
                s.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
                a.startActivity(s);
                return "ALLOW";
            }
            Uri uri = Uri.parse("content://" + a.getPackageName() + ".tagupdate/" + f.getName());
            Intent i = new Intent(Intent.ACTION_VIEW);
            i.setDataAndType(uri, "application/vnd.android.package-archive");
            i.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION | Intent.FLAG_ACTIVITY_NEW_TASK);
            a.startActivity(i);
            return "";
        } catch (Exception e) {
            return e.toString();
        }
    }

    /** Shares only the downloaded update (cache/update/<name>) with the installer. */
    public static class Provider extends ContentProvider {
        private File fileFor(Uri uri) throws FileNotFoundException {
            String name = uri.getLastPathSegment();
            if (name == null || name.contains("/") || name.contains("..")) throw new FileNotFoundException("bad name");
            File f = new File(new File(getContext().getCacheDir(), "update"), name);
            if (!f.exists()) throw new FileNotFoundException(f.getPath());
            return f;
        }
        @Override public boolean onCreate() { return true; }
        @Override public String getType(Uri uri) { return "application/vnd.android.package-archive"; }
        @Override public ParcelFileDescriptor openFile(Uri uri, String mode) throws FileNotFoundException {
            return ParcelFileDescriptor.open(fileFor(uri), ParcelFileDescriptor.MODE_READ_ONLY);
        }
        @Override public Cursor query(Uri uri, String[] projection, String selection, String[] args, String sort) {
            try {
                File f = fileFor(uri);
                MatrixCursor c = new MatrixCursor(new String[] { OpenableColumns.DISPLAY_NAME, OpenableColumns.SIZE });
                c.addRow(new Object[] { f.getName(), f.length() });
                return c;
            } catch (FileNotFoundException e) { return null; }
        }
        @Override public Uri insert(Uri uri, ContentValues v) { return null; }
        @Override public int delete(Uri uri, String s, String[] a) { return 0; }
        @Override public int update(Uri uri, ContentValues v, String s, String[] a) { return 0; }
    }
}
