import com.nomagic.magicdraw.core.Application
import com.nomagic.magicdraw.openapi.uml.SessionManager
import com.nomagic.uml2.ext.magicdraw.classes.mdkernel.Classifier
import com.nomagic.uml2.ext.magicdraw.classes.mdinterfaces.Interface
import com.nomagic.uml2.ext.magicdraw.classes.mdkernel.Package as UmlPackage

// MagicDraw macro: marks ICanvas (Bridge) and IMonstroState (State) abstract. Both have abstract operations,
// and MagicDraw's validation draws a red box around a classifier with abstract operations that isn't
// abstract itself ("If at least one behavioral feature of classifier is abstract, classifier should be abstract").
// Run it like the other macros (elements locked for edit), then Commit Project.
class AbstractInterfaceFixer {
    static final List<String> NAMES = ['ICanvas', 'IMonstroState']

    void run(project) {
        def out = { String m -> Application.getInstance().getGUILog().showMessage(m) }
        if (project == null) { out('Open the team project first.'); return }
        def hits = []
        def walk
        walk = { e ->
            if (e instanceof Interface && e.getName() in NAMES && !e.isAbstract()) hits << e
            e.getOwnedElement().each { c -> if (c instanceof UmlPackage || c instanceof Classifier) walk(c) }
        }
        walk(project.getPrimaryModel())
        def locked = hits.findAll { !it.isEditable() }
        if (locked) { out("Not locked for edit, nothing was changed: ${locked.collect { it.getQualifiedName() }.join(', ')}"); return }
        if (!hits) { out('ICanvas and IMonstroState are already abstract. Nothing was changed.'); return }
        def sm = SessionManager.getInstance()
        sm.createSession(project, 'Make ICanvas and IMonstroState abstract')
        hits.each { it.setAbstract(true) }
        sm.closeSession(project)
        out("Made abstract: ${hits.collect { it.getQualifiedName() }.join(', ')}. Edit > Undo reverts it.")
    }
}

new AbstractInterfaceFixer().run(Application.getInstance().getProject())
