-- S9: a user function inlined from its body: an early return inside a loop, called twice
-- with different actuals. ghdl synth: no registers; the outputs are logic.
library ieee;
use ieee.std_logic_1164.all;

entity s9_inline_fn is
  port (a, b : in std_logic_vector(3 downto 0); ya, yb : out integer range 0 to 4);
end entity;

architecture rtl of s9_inline_fn is
  function first_one(v : std_logic_vector(3 downto 0)) return integer is
  begin
    for i in 0 to 3 loop
      if v(i) = '1' then
        return i;
      end if;
    end loop;
    return 4;
  end function;
begin
  ya <= first_one(a);
  yb <= first_one(b);
end architecture;
