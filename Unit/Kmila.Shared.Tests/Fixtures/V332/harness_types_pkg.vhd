-- v3.3.2 F: port types of a package (an enumeration, a record, an array of vectors) for the typed harness.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;
package harness_types_pkg is
  type state is (idle, run, done);
  type cmd_t is (stop, go);
  type pkt is record
    valid : std_logic;
    len   : unsigned(3 downto 0);
    kind  : state;
    ok    : boolean;
    n     : integer range 0 to 15;
  end record;
  type word_array is array (0 to 3) of std_logic_vector(7 downto 0);
end package;
