package sp2 is
  subtype small is integer range 3 to 15;
end package;
use work.sp2.all;
entity int_subtype_pkg is
end entity;
architecture sim of int_subtype_pkg is

begin
  process
    variable v : small;
  begin
    report "left=" & integer'image(v) & " low=" & integer'image(small'low) & " high=" & integer'image(small'high);
    wait;
  end process;
end architecture;
